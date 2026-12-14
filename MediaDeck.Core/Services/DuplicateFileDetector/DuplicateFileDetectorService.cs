using MediaDeck.Common.Base;
using MediaDeck.Composition.Database;
using MediaDeck.Composition.Enum;
using Microsoft.Extensions.Logging;

namespace MediaDeck.Core.Services.DuplicateFileDetector;

/// <summary>
/// 重複ファイル検出モデル
/// </summary>
[Inject(InjectServiceLifetime.Transient)]
public class DuplicateFileDetectorService : ModelBase {
	/// <summary>
	/// 「類似」で似ているとみなす違うビット数の初期値
	/// </summary>
	public const int DefaultSimilarityThreshold = 6;

	private readonly IDbContextFactory<MediaDeckDbContext> _dbFactory;
	private readonly ILogger<DuplicateFileDetectorService>? _logger;
	private readonly IPerceptualHashCalculator? _perceptualHashCalculator;
	private readonly IFilePathService? _filePathService;
	private readonly IDatabaseWriteCoordinator? _databaseWriteCoordinator;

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

	/// <summary>
	/// 「類似」で知覚ハッシュを計算し終えた画像の数
	/// </summary>
	public ReactiveProperty<int> HashedCount {
		get;
	} = new(0);

	/// <summary>
	/// 「類似」で知覚ハッシュを計算する画像の数（計算が要らないときは 0）
	/// </summary>
	public ReactiveProperty<int> HashTargetCount {
		get;
	} = new(0);

	/// <summary>
	/// <see cref="DuplicateFileDetectorService"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="dbFactory">データベースコンテキストファクトリ</param>
	/// <param name="logger">ロガー</param>
	/// <param name="perceptualHashCalculator">知覚ハッシュの計算サービス（「類似」で使う）</param>
	/// <param name="filePathService">サムネイルのパスを解決するサービス（「類似」で使う）</param>
	/// <param name="databaseWriteCoordinator">データベース書き込み直列化サービス（「類似」で使う）</param>
	public DuplicateFileDetectorService(
		IDbContextFactory<MediaDeckDbContext> dbFactory,
		ILogger<DuplicateFileDetectorService>? logger = null,
		IPerceptualHashCalculator? perceptualHashCalculator = null,
		IFilePathService? filePathService = null,
		IDatabaseWriteCoordinator? databaseWriteCoordinator = null) {
		this._dbFactory = dbFactory;
		this._logger = logger;
		this._perceptualHashCalculator = perceptualHashCalculator;
		this._filePathService = filePathService;
		this._databaseWriteCoordinator = databaseWriteCoordinator;
	}

	/// <summary>
	/// 重複ファイルを検出する
	/// </summary>
	/// <param name="useFullHash">完全ハッシュを使用するか（falseの場合はPreHashを使用）</param>
	/// <remarks>
	/// 失敗した場合は例外を外に出さず、<see cref="HasError"/> を true にします。
	/// 存在しないファイルは対象外です。PreHash は先頭 1MB だけのハッシュのため、ファイルサイズも一致するものだけを重複とみなします。
	/// </remarks>
	public Task DetectDuplicatesAsync(bool useFullHash) {
		return this.DetectAsync(useFullHash ? DuplicateDetectionMode.FullHash : DuplicateDetectionMode.PreHash);
	}

	/// <summary>
	/// 重複ファイルまたは似ている画像を検出する
	/// </summary>
	/// <param name="mode">見つけ方</param>
	/// <param name="similarityThreshold">「類似」で似ているとみなす違うビット数（0〜64）</param>
	/// <param name="cancellationToken">キャンセルトークン</param>
	/// <remarks>
	/// 失敗した場合は例外を外に出さず、<see cref="HasError"/> を true にします。
	/// 「類似」では、まだ知覚ハッシュがない（またはファイルが更新された）画像の知覚ハッシュを計算して保存してから比べます。
	/// </remarks>
	public async Task DetectAsync(DuplicateDetectionMode mode, int similarityThreshold = DefaultSimilarityThreshold, CancellationToken cancellationToken = default) {
		var useFullHash = mode == DuplicateDetectionMode.FullHash;
		this.IsDetecting.Value = true;
		this.IsCompleted.Value = false;
		this.HasError.Value = false;
		this.DuplicateGroups.Clear();
		this.DuplicateGroupCount.Value = 0;
		this.DuplicateFileCount.Value = 0;
		this.ReclaimableSize.Value = 0;

		try {
			List<DuplicateFileGroup> groups;

			if (mode == DuplicateDetectionMode.Similar) {
				// 結果の一覧は画面に結び付いているため、続きは呼び出し元のスレッドに戻して行う
				groups = await this.DetectSimilarAsync(Math.Clamp(similarityThreshold, 0, SimilarImageGrouper.MaxDistance), cancellationToken);
			} else if (useFullHash) {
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
	/// 知覚ハッシュの近い画像をまとめます。足りない知覚ハッシュは計算して保存します。
	/// </summary>
	/// <param name="threshold">似ているとみなす違うビット数</param>
	/// <param name="cancellationToken">キャンセルトークン</param>
	/// <returns>似ている画像のグループ</returns>
	private async Task<List<DuplicateFileGroup>> DetectSimilarAsync(int threshold, CancellationToken cancellationToken) {
		if (this._perceptualHashCalculator == null) {
			throw new InvalidOperationException("知覚ハッシュの計算サービスがありません。");
		}

		List<SimilarCandidate> candidates;
		await using (var db = await this._dbFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false)) {
			candidates = await db.MediaItems
				.Where(x => x.IsExists && x.MediaType == MediaType.Image)
				.Select(x => new SimilarCandidate(
					x.MediaItemId,
					x.FilePath,
					x.IsAutoGeneratedThumbnail ? x.ThumbnailFileName : null,
					x.ThumbnailSize,
					x.PerceptualHashUpdatedTime == null || x.PerceptualHashUpdatedTime < x.ModifiedTime ? null : x.PerceptualHash))
				.ToListAsync(cancellationToken)
				.ConfigureAwait(false);
		}

		await this.UpdatePerceptualHashesAsync(candidates, cancellationToken).ConfigureAwait(false);

		var hashed = candidates
			.Where(x => x.Hash != null)
			.Select(x => (x.Id, Hash: x.Hash!.Value))
			.ToList();
		var groupIds = await Task.Run(() => SimilarImageGrouper.Group(hashed, threshold), cancellationToken).ConfigureAwait(false);
		if (groupIds.Count == 0) {
			return [];
		}

		var ids = groupIds.SelectMany(x => x).ToList();
		await using var itemDb = await this._dbFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
		var items = await itemDb.MediaItems
			.Include(x => x.MediaItemTags)
			.ThenInclude(x => x.Tag)
			.ThenInclude(x => x.TagCategory)
			.Include(x => x.MediaItemTags)
			.ThenInclude(x => x.Tag)
			.ThenInclude(x => x.TagAliases)
			.Where(x => ids.Contains(x.MediaItemId))
			.ToDictionaryAsync(x => x.MediaItemId, cancellationToken)
			.ConfigureAwait(false);
		return groupIds
			.Select(group => group.Where(items.ContainsKey).Select(id => items[id]).OrderBy(f => f.FilePath).ToList())
			.Where(files => files.Count > 1)
			.Select(files => new DuplicateFileGroup { Hash = $"similar:{files[0].MediaItemId}", Files = files })
			.ToList();
	}

	/// <summary>
	/// 知覚ハッシュがまだない画像の知覚ハッシュを計算して保存します。進み具合を <see cref="HashedCount"/> に出します。
	/// </summary>
	/// <param name="candidates">対象の画像（計算した値をここにも入れます）</param>
	/// <param name="cancellationToken">キャンセルトークン</param>
	private async Task UpdatePerceptualHashesAsync(List<SimilarCandidate> candidates, CancellationToken cancellationToken) {
		var targets = candidates.Select((x, i) => (Candidate: x, Index: i)).Where(x => x.Candidate.Hash == null).ToList();
		this.HashedCount.Value = 0;
		this.HashTargetCount.Value = targets.Count;
		if (targets.Count == 0) {
			return;
		}

		const int batchSize = 200;
		var done = 0;
		foreach (var batch in targets.Chunk(batchSize)) {
			cancellationToken.ThrowIfCancellationRequested();
			var results = new (long Id, long? Hash)[batch.Length];
			await Parallel.ForEachAsync(
				Enumerable.Range(0, batch.Length),
				new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, Environment.ProcessorCount / 2), CancellationToken = cancellationToken },
				(i, _) => {
					var candidate = batch[i].Candidate;
					results[i] = (candidate.Id, this.CalculateHash(candidate));
					return ValueTask.CompletedTask;
				}).ConfigureAwait(false);

			foreach (var (target, result) in batch.Zip(results)) {
				candidates[target.Index] = target.Candidate with {
					Hash = result.Hash
				};
			}
			await this.SavePerceptualHashesAsync(results, cancellationToken).ConfigureAwait(false);
			done += batch.Length;
			this.HashedCount.Value = done;
		}
	}

	/// <summary>
	/// 1 つの画像の知覚ハッシュを計算します。自動生成のサムネイルがあればそれを使い、無ければ元の画像を読みます。
	/// </summary>
	/// <param name="candidate">対象の画像</param>
	/// <returns>知覚ハッシュ。読めない場合は null</returns>
	private long? CalculateHash(SimilarCandidate candidate) {
		if (candidate.ThumbnailFileName is { } thumbnail && this._filePathService != null) {
			var thumbnailPath = this._filePathService.GetThumbnailAbsoluteFilePath(thumbnail, candidate.ThumbnailSize);
			if (File.Exists(thumbnailPath) && this._perceptualHashCalculator!.Calculate(thumbnailPath) is { } fromThumbnail) {
				return fromThumbnail;
			}
		}
		return this._perceptualHashCalculator!.Calculate(candidate.FilePath);
	}

	/// <summary>
	/// 計算した知覚ハッシュを保存します。読めなかった画像も、同じファイルを何度も読み直さないよう更新日時だけ記録します。
	/// </summary>
	/// <param name="results">ID と知覚ハッシュ</param>
	/// <param name="cancellationToken">キャンセルトークン</param>
	private async Task SavePerceptualHashesAsync(IReadOnlyList<(long Id, long? Hash)> results, CancellationToken cancellationToken) {
		async Task SaveAsync(CancellationToken ct) {
			await using var db = await this._dbFactory.CreateDbContextAsync(ct).ConfigureAwait(false);
			var ids = results.Select(x => x.Id).ToList();
			var items = await db.MediaItems.Where(x => ids.Contains(x.MediaItemId)).ToDictionaryAsync(x => x.MediaItemId, ct).ConfigureAwait(false);
			var now = DateTime.Now;
			foreach (var (id, hash) in results) {
				if (items.TryGetValue(id, out var item)) {
					item.PerceptualHash = hash;
					item.PerceptualHashUpdatedTime = now;
				}
			}
			await db.SaveChangesAsync(ct).ConfigureAwait(false);
		}

		if (this._databaseWriteCoordinator != null) {
			await this._databaseWriteCoordinator.ExecuteAsync(SaveAsync, cancellationToken).ConfigureAwait(false);
		} else {
			await SaveAsync(cancellationToken).ConfigureAwait(false);
		}
	}

	/// <summary>
	/// 「類似」の比較対象の画像
	/// </summary>
	/// <param name="Id">メディアアイテム ID</param>
	/// <param name="FilePath">ファイルパス</param>
	/// <param name="ThumbnailFileName">自動生成のサムネイルのファイル名（無ければ null）</param>
	/// <param name="ThumbnailSize">サムネイルのサイズ</param>
	/// <param name="Hash">保存済みの最新の知覚ハッシュ（無ければ null）</param>
	private sealed record SimilarCandidate(long Id, string FilePath, string? ThumbnailFileName, int ThumbnailSize, long? Hash);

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