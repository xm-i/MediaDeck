using MediaDeck.Common.Base;
using MediaDeck.Composition.Database;
using Microsoft.Extensions.Logging;

namespace MediaDeck.Core.Services.DuplicateFileDetector;

/// <summary>
/// 重複ファイル検出モデル
/// </summary>
[Inject(InjectServiceLifetime.Transient)]
public class DuplicateFileDetectorService : ModelBase {
	private readonly IDbContextFactory<MediaDeckDbContext> _dbFactory;
	private readonly ILogger<DuplicateFileDetectorService>? _logger;

	/// <summary>
	/// 重複ファイルグループリスト
	/// </summary>
	public ObservableList<DuplicateFileGroup> DuplicateGroups {
		get;
	} = [];

	/// <summary>
	/// 検出中フラグ
	/// </summary>
	public ReactiveProperty<bool> IsDetecting {
		get;
	} = new(false);

	/// <summary>
	/// 検出完了フラグ（検出に失敗した場合は false のまま）
	/// </summary>
	public ReactiveProperty<bool> IsCompleted {
		get;
	} = new(false);

	/// <summary>
	/// 直近の検出が失敗したかどうか
	/// </summary>
	public ReactiveProperty<bool> HasError {
		get;
	} = new(false);

	/// <summary>
	/// 重複グループ数
	/// </summary>
	public ReactiveProperty<int> DuplicateGroupCount {
		get;
	} = new(0);

	/// <summary>
	/// 重複ファイル総数
	/// </summary>
	public ReactiveProperty<int> DuplicateFileCount {
		get;
	} = new(0);

	/// <summary>
	/// 各グループで 1 ファイルだけ残した場合に空けられる容量の合計（バイト）
	/// </summary>
	public ReactiveProperty<long> ReclaimableSize {
		get;
	} = new(0);

	public DuplicateFileDetectorService(IDbContextFactory<MediaDeckDbContext> dbFactory, ILogger<DuplicateFileDetectorService>? logger = null) {
		this._dbFactory = dbFactory;
		this._logger = logger;
	}

	/// <summary>
	/// 重複ファイルを検出する
	/// </summary>
	/// <param name="useFullHash">完全ハッシュを使用するか（falseの場合はPreHashを使用）</param>
	/// <param name="cancellationToken">キャンセルトークン</param>
	/// <remarks>
	/// 失敗した場合は例外を外に出さず、<see cref="HasError"/> を true にします。
	/// キャンセルされた場合は例外を外に出さず、<see cref="HasError"/> や <see cref="IsCompleted"/> を true にせず終了します。
	/// 存在しないファイルは対象外です。PreHash は先頭 1MB だけのハッシュのため、ファイルサイズも一致するものだけを重複とみなします。
	/// </remarks>
	public async Task DetectDuplicatesAsync(bool useFullHash, CancellationToken cancellationToken = default) {
		this.IsDetecting.Value = true;
		this.IsCompleted.Value = false;
		this.HasError.Value = false;
		this.DuplicateGroups.Clear();
		this.DuplicateGroupCount.Value = 0;
		this.DuplicateFileCount.Value = 0;
		this.ReclaimableSize.Value = 0;

		try {
			List<DuplicateFileGroup> groups;

			if (useFullHash) {
				await using var db = await this._dbFactory.CreateDbContextAsync(cancellationToken);
				groups = await db.MediaItems
					.Include(x => x.MediaItemTags)
					.ThenInclude(x => x.Tag)
					.ThenInclude(x => x.TagCategory)
					.Include(x => x.MediaItemTags)
					.ThenInclude(x => x.Tag)
					.ThenInclude(x => x.TagAliases)
					.Where(x => x.IsExists && x.FullHash != null)
					.GroupBy(x => x.FullHash!)
					.Where(g => g.Count() > 1)
					.Select(g => new DuplicateFileGroup { Hash = g.Key, Files = g.OrderBy(f => f.FilePath).ToList() })
					.ToListAsync(cancellationToken);
			} else {
				await using var db = await this._dbFactory.CreateDbContextAsync(cancellationToken);
				groups = await db.MediaItems
					.Include(x => x.MediaItemTags)
					.ThenInclude(x => x.Tag)
					.ThenInclude(x => x.TagCategory)
					.Include(x => x.MediaItemTags)
					.ThenInclude(x => x.Tag)
					.ThenInclude(x => x.TagAliases)
					.Where(x => x.IsExists && x.PreHash != null)
					// 先頭 1MB が同じでもサイズが違えば別ファイルのため、サイズも一致するものだけをまとめる
					.GroupBy(x => new { PreHash = x.PreHash!, x.FileSize })
					.Where(g => g.Count() > 1)
					.Select(g => new DuplicateFileGroup { Hash = g.Key.PreHash, Files = g.OrderBy(f => f.FilePath).ToList() })
					.ToListAsync(cancellationToken);
			}

			foreach (var group in groups.OrderBy(x => x.RepresentativeFileName)) {
				this.DuplicateGroups.Add(group);
			}

			this.UpdateSummary();
			this.IsCompleted.Value = true;
		} catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) {
			this.DuplicateGroups.Clear();
		} catch (Exception ex) {
			this._logger?.LogError(ex, "重複ファイルの検出に失敗しました。");
			this.DuplicateGroups.Clear();
			this.HasError.Value = true;
		} finally {
			this.IsDetecting.Value = false;
		}
	}

	/// <summary>
	/// ごみ箱へ移動するなどしてライブラリから無くなったファイルを、検出結果から外します。
	/// ファイルが 1 つ以下になったグループは重複ではなくなるため、一覧から外します。
	/// </summary>
	/// <param name="mediaItemIds">外すメディアアイテムの ID 一覧。</param>
	public void RemoveFiles(IReadOnlyCollection<long> mediaItemIds) {
		if (mediaItemIds.Count == 0) {
			return;
		}
		for (var i = this.DuplicateGroups.Count - 1; i >= 0; i--) {
			var group = this.DuplicateGroups[i];
			if (!group.Files.Any(f => mediaItemIds.Contains(f.MediaItemId))) {
				continue;
			}
			var remaining = group.Files.Where(f => !mediaItemIds.Contains(f.MediaItemId)).ToList();
			if (remaining.Count > 1) {
				// 一覧の表示（件数など）を更新するため、グループごと差し替える
				this.DuplicateGroups[i] = new DuplicateFileGroup { Hash = group.Hash, Files = remaining };
			} else {
				this.DuplicateGroups.RemoveAt(i);
			}
		}
		this.UpdateSummary();
	}

	/// <summary>
	/// グループ数・ファイル数・空けられる容量を、今の検出結果から計算し直します。
	/// </summary>
	private void UpdateSummary() {
		this.DuplicateGroupCount.Value = this.DuplicateGroups.Count;
		this.DuplicateFileCount.Value = this.DuplicateGroups.Sum(g => g.Files.Count);
		this.ReclaimableSize.Value = this.DuplicateGroups.Sum(g => g.ReclaimableSize);
	}
}