using System.Text;
using MediaDeck.Common.Base;
using MediaDeck.Common.Utilities;
using MediaDeck.Composition.Database;
using MediaDeck.Composition.Interfaces;
using MediaDeck.Composition.Interfaces.Notifications;
using MediaDeck.Composition.Interfaces.Threading;
using MediaDeck.Composition.Stores.State.Model;
using MediaDeck.Core.Models.Files.SearchConditions;
using MediaDeck.Core.Models.Maps;
using MediaDeck.Core.Models.NotificationDispatcher;
using MediaDeck.Core.Models.Repositories.Objects;

namespace MediaDeck.Core.Models.Repositories;

/// <summary>
/// 場所（住所）の階層構造および検索候補への反映を管理するリポジトリ。
/// </summary>
[Inject(InjectServiceLifetime.Scoped)]
public class AddressRepository : RepositoryBase {
	private static readonly HashSet<string> IgnoredTypes = new(StringComparer.OrdinalIgnoreCase) {
		"postcode",
		"country_code",
	};

	private readonly IDbContextFactory<MediaDeckDbContext> _dbFactory;
	private readonly ISearchConditionNotificationDispatcher _searchConditionNotificationDispatcher;
	private readonly TabStateModel _tabState;
	private readonly IUiDispatcher _uiDispatcher;
	private readonly IStringProvider _stringProvider;
	private readonly AsyncLock _asyncLock = new();
	private readonly TreeExpansionTracker _expansionTracker;
	private string? _currentSnapshotSignature;

	/// <summary>
	/// <see cref="AddressRepository"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="dbFactory">データベースコンテキストファクトリ。</param>
	/// <param name="searchConditionNotificationDispatcher">検索条件通知ディスパッチャ。</param>
	/// <param name="tabState">タブ状態モデル。</param>
	/// <param name="uiDispatcher">UI スレッドディスパッチャー。</param>
	/// <param name="stringProvider">文字列リソースプロバイダー。</param>
	public AddressRepository(
		IDbContextFactory<MediaDeckDbContext> dbFactory,
		ISearchConditionNotificationDispatcher searchConditionNotificationDispatcher,
		TabStateModel tabState,
		IUiDispatcher uiDispatcher,
		IStringProvider stringProvider) {
		this._dbFactory = dbFactory;
		this._searchConditionNotificationDispatcher = searchConditionNotificationDispatcher;
		this._tabState = tabState;
		this._uiDispatcher = uiDispatcher;
		this._stringProvider = stringProvider;
		this._expansionTracker = new TreeExpansionTracker(tabState.ExpandedAddressPaths, StringComparer.Ordinal);
		this.RootAddress = new ReactiveProperty<AddressObject>().AddTo(this.CompositeDisposable);

		this.SubscribeReload(FileNotifications.FileRegistered.Select(_ => Unit.Default), TimeSpan.FromSeconds(1));
		this.SubscribeReload(FileNotifications.FilesChanged, TimeSpan.FromMilliseconds(500));
		this.SubscribeReload(FileNotifications.FileReanalyzed.Select(_ => Unit.Default), TimeSpan.FromSeconds(1));
		this.SubscribeReload(FileNotifications.ReanalysisBatchCompleted, TimeSpan.FromMilliseconds(500));
		this.SubscribeReload(FileNotifications.PositionsUpdated, TimeSpan.FromMilliseconds(300));
	}

	/// <summary>
	/// ルート住所ノードを取得します。
	/// </summary>
	public ReactiveProperty<AddressObject> RootAddress {
		get;
	}

	/// <summary>
	/// データベースから住所階層をバックグラウンドで読み込み、UI スレッド上でツリーを反映します。
	/// </summary>
	/// <param name="cancellationToken">キャンセルトークン。</param>
	/// <returns>読み込み処理を表すタスク。</returns>
	public override async Task Load(CancellationToken cancellationToken = default) {
		if (this.DisposeState != DisposeState.NotDisposed) {
			return;
		}
		cancellationToken.ThrowIfCancellationRequested();

		using var _ = await this._asyncLock.LockAsync(cancellationToken).ConfigureAwait(false);
		if (this.DisposeState != DisposeState.NotDisposed) {
			return;
		}
		cancellationToken.ThrowIfCancellationRequested();

		var loadResult = await Task.Run(async () => {
			await using var db = await this._dbFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
			var itemCounts = await db.MediaItems
				.AsNoTracking()
				.Where(x => x.Latitude != null && x.Longitude != null)
				.GroupBy(x => new { Latitude = x.Latitude!.Value, Longitude = x.Longitude!.Value })
				.Select(x => new { x.Key.Latitude, x.Key.Longitude, Count = x.LongCount() })
				.ToListAsync(cancellationToken)
				.ConfigureAwait(false);

			if (itemCounts.Count == 0) {
				var emptySignature = string.Empty;
				if (string.Equals(this._currentSnapshotSignature, emptySignature, StringComparison.Ordinal)) {
					return new AddressLoadResult(false, emptySignature, null);
				}
				return new AddressLoadResult(true, emptySignature, CreateEmptyRoot());
			}

			var countByCoord = itemCounts.ToDictionary(x => (x.Latitude, x.Longitude), x => x.Count);
			var positions = await db.Positions
				.AsNoTracking()
				.Include(p => p.Addresses)
				.ToListAsync(cancellationToken)
				.ConfigureAwait(false);

			var entries = new List<PositionEntry>();
			foreach (var position in positions) {
				cancellationToken.ThrowIfCancellationRequested();
				if (!countByCoord.TryGetValue((position.Latitude, position.Longitude), out var fileCount) || fileCount <= 0) {
					continue;
				}
				var ordered = position.Addresses
					.Where(pa => !IgnoredTypes.Contains(pa.Type))
					.OrderBy(pa => pa.SequenceNumber)
					.Select(pa => (pa.Type, pa.Name))
					.ToArray();
				entries.Add(new PositionEntry(position.Latitude, position.Longitude, position.IsAcquired, fileCount, ordered));
			}

			var signature = BuildSignature(entries);
			if (string.Equals(this._currentSnapshotSignature, signature, StringComparison.Ordinal)) {
				return new AddressLoadResult(false, signature, null);
			}

			var root = this.BuildAddressTree(entries);
			return new AddressLoadResult(true, signature, root);
		}, cancellationToken).ConfigureAwait(false);

		if (!loadResult.Changed) {
			if (this.RootAddress.Value is not null || this.DisposeState != DisposeState.NotDisposed) {
				return;
			}
			cancellationToken.ThrowIfCancellationRequested();

			var emptyRoot = CreateEmptyRoot();
			await this._uiDispatcher.RunAsync(() => {
				if (this.DisposeState != DisposeState.NotDisposed || cancellationToken.IsCancellationRequested) {
					return;
				}
				this.RootAddress.Value ??= emptyRoot;
			}).ConfigureAwait(false);
			return;
		}

		if (this.DisposeState != DisposeState.NotDisposed) {
			return;
		}
		cancellationToken.ThrowIfCancellationRequested();

		var newRoot = loadResult.RootAddress!;
		await this._uiDispatcher.RunAsync(() => {
			if (this.DisposeState != DisposeState.NotDisposed || cancellationToken.IsCancellationRequested) {
				return;
			}
			this._currentSnapshotSignature = loadResult.Signature;
			var currentRoot = this.RootAddress.Value;
			if (currentRoot is not { ChildAddresses.Count: > 0 }) {
				this._expansionTracker.Apply(newRoot);
				this.Restore(newRoot);
				this._expansionTracker.Track(newRoot);
				this.RootAddress.Value = newRoot;
				return;
			}

			currentRoot.MergeFrom(newRoot);
			this._expansionTracker.Apply(currentRoot);
			this._expansionTracker.Track(currentRoot);
			this.RootAddress.ForceNotify();
		}).ConfigureAwait(false);
	}

	/// <summary>
	/// 選択された住所ノードを検索条件として設定します。
	/// 同じ検索行の既存 <see cref="AddressSearchCondition"/> のみを置き換え、フォルダ／アルバム条件とは共存させます。
	/// </summary>
	/// <param name="addressObject">対象の住所ノード。</param>
	/// <param name="target">適用先の行指定（省略時は先頭行）。</param>
	public void SetAddressCondition(AddressObject addressObject, SearchConditionRowTarget? target = null) {
		ArgumentNullException.ThrowIfNull(addressObject);
		this._searchConditionNotificationDispatcher.UpdateRequest.OnNext(x => {
			SearchConditionRows.ApplyToTarget(
				x,
				target ?? SearchConditionRowTarget.FirstRow,
				c => c is AddressSearchCondition,
				() => new AddressSearchCondition { Address = addressObject.Address, IncludeSubDirectories = true });
		});
	}

	/// <summary>
	/// ルート配下のすべての住所ノードを列挙します。
	/// </summary>
	/// <returns>住所ノードの一覧。未ロードの場合は空。</returns>
	public IEnumerable<AddressObject> GetAllAddresses() {
		var root = this.RootAddress.Value;
		if (root is null) {
			return [];
		}
		return EnumerateDescendants(root);
	}

	/// <summary>
	/// 通知ストリームを間引いて再読み込みへ接続します。
	/// </summary>
	private void SubscribeReload(Observable<Unit> source, TimeSpan throttle) {
		source
			.ThrottleLast(throttle)
			.SubscribeAwait(async (_, ct) => {
				try {
					await this.Load(ct).ConfigureAwait(false);
				} catch (OperationCanceledException) when (ct.IsCancellationRequested) {
					// 破棄によるキャンセルは無視する
				}
			}, AwaitOperation.Sequential, false)
			.AddTo(this.CompositeDisposable);
	}

	/// <summary>
	/// 座標ごとの住所階層とファイル件数からツリー全体を構築します。
	/// </summary>
	private AddressObject BuildAddressTree(List<PositionEntry> entries) {
		var rootAddress = new Address();
		var rootPath = string.Empty;
		var normalEntries = entries.Where(e => e.Addresses.Length > 0).ToArray();
		var children = BuildNormalChildren(null, rootPath, rootAddress, normalEntries, depth: 0);

		var unacquiredCount = entries.Where(e => e.Addresses.Length == 0 && !e.IsAcquired).Sum(e => e.FileCount);
		if (unacquiredCount > 0) {
			var address = new Address { Parent = rootAddress, IsYet = true, IsFailure = false, Name = null };
			var label = this._stringProvider.GetString("SearchToken_Address_NotAcquired");
			children.Add(new AddressObject(null, AddressObject.UnacquiredNodePath, address, label, unacquiredCount, []));
		}

		var unavailableCount = entries.Where(e => e.Addresses.Length == 0 && e.IsAcquired).Sum(e => e.FileCount);
		if (unavailableCount > 0) {
			var address = new Address { Parent = rootAddress, IsYet = false, IsFailure = true, Name = null };
			var label = this._stringProvider.GetString("SearchToken_Address_Unavailable");
			children.Add(new AddressObject(null, AddressObject.UnavailableNodePath, address, label, unavailableCount, []));
		}

		var totalCount = entries.Sum(e => e.FileCount);
		return new AddressObject(null, rootPath, rootAddress, string.Empty, totalCount, children);
	}

	/// <summary>
	/// 指定した深さ（0 = 最上位）の通常住所子ノード一覧を再帰的に構築します。
	/// </summary>
	private static List<AddressObject> BuildNormalChildren(
		AddressObject? parentObject,
		string parentPath,
		Address parentAddress,
		PositionEntry[] entries,
		int depth) {
		return entries
			.Where(e => e.Addresses.Length > depth)
			.GroupBy(e => e.Addresses[depth])
			.OrderBy(g => g.Key.Name, StringComparer.CurrentCultureIgnoreCase)
			.ThenBy(g => g.Key.Type, StringComparer.Ordinal)
			.Select(group => {
				var nodePath = AddressObject.BuildNormalNodePath(parentPath, group.Key.Type, group.Key.Name);
				var address = new Address {
					Parent = parentAddress,
					Type = group.Key.Type,
					Name = group.Key.Name,
				};
				var groupEntries = group.ToArray();
				var node = new AddressObject(parentObject, nodePath, address, group.Key.Name, groupEntries.Sum(e => e.FileCount), []);
				var grandchildren = BuildNormalChildren(node, nodePath, address, groupEntries, depth + 1);
				foreach (var child in grandchildren) {
					node.ChildAddresses.Add(child);
				}
				return node;
			})
			.ToList();
	}

	/// <summary>
	/// タブ状態に保存された住所検索条件の経路を自動展開します。
	/// </summary>
	private void Restore(AddressObject rootAddress) {
		foreach (var condition in this._tabState.SearchState.SearchCondition.OfType<AddressSearchCondition>()) {
			var target = condition.Address;
			if (target.IsYet || target.IsFailure) {
				continue;
			}
			var chain = BuildChain(target);
			if (chain.Count <= 1) {
				continue;
			}

			var current = rootAddress;
			// 末尾ノード自身ではなく、その親までの祖先を展開する
			for (var i = 0; i < chain.Count - 1; i++) {
				var segment = chain[i];
				var child = current.ChildAddresses.FirstOrDefault(x =>
					!x.IsSpecialNode
					&& string.Equals(x.Address.Type, segment.Type, StringComparison.Ordinal)
					&& string.Equals(x.Address.Name, segment.Name, StringComparison.Ordinal));
				if (child is null) {
					break;
				}
				child.IsExpanded = true;
				current = child;
			}
		}
	}

	/// <summary>
	/// <see cref="Address"/> からルート直下〜自身までの階層一覧（昇順）を返します。
	/// </summary>
	private static List<(string Type, string Name)> BuildChain(Address address) {
		var result = new List<(string Type, string Name)>();
		var current = address;
		while (current is { Type: not null } && current.Name is not null) {
			result.Add((current.Type, current.Name));
			current = current.Parent;
		}
		result.Reverse();
		return result;
	}

	/// <summary>
	/// 座標・取得状態・住所階層・ファイル件数の変化を検知するスナップショット文字列を作ります。
	/// </summary>
	private static string BuildSignature(List<PositionEntry> entries) {
		var sb = new StringBuilder();
		foreach (var entry in entries.OrderBy(e => e.Latitude).ThenBy(e => e.Longitude)) {
			sb.Append(entry.Latitude).Append(',').Append(entry.Longitude)
				.Append('|').Append(entry.IsAcquired ? '1' : '0')
				.Append('|').Append(entry.FileCount)
				.Append('|');
			foreach (var (type, name) in entry.Addresses) {
				sb.Append(type).Append('=').Append(name).Append(';');
			}
			sb.Append('\n');
		}
		return sb.ToString();
	}

	/// <summary>
	/// 空のルートノードを生成します。
	/// </summary>
	private static AddressObject CreateEmptyRoot() {
		return new AddressObject(null, string.Empty, new Address(), string.Empty, 0, []);
	}

	/// <summary>
	/// 指定ノード配下の全子孫ノードを列挙します。
	/// </summary>
	private static IEnumerable<AddressObject> EnumerateDescendants(AddressObject root) {
		foreach (var child in root.ChildAddresses) {
			yield return child;
			foreach (var descendant in EnumerateDescendants(child)) {
				yield return descendant;
			}
		}
	}

	/// <summary>
	/// ツリー構築用の 1 座標分のスナップショット。
	/// </summary>
	private readonly record struct PositionEntry(
		double Latitude,
		double Longitude,
		bool IsAcquired,
		long FileCount,
		(string Type, string Name)[] Addresses);

	/// <summary>
	/// バックグラウンド読み込み処理の結果。
	/// </summary>
	private readonly record struct AddressLoadResult(bool Changed, string Signature, AddressObject? RootAddress);
}