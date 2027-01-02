using System.Diagnostics;
using MediaDeck.Common.Utilities;
using MediaDeck.Composition.Database;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces.Tags;
using MediaDeck.Composition.Objects;
using MediaDeck.Core.Models.NotificationDispatcher;
using Microsoft.Extensions.Logging;

namespace MediaDeck.Core.Services.AnnotationImport;

/// <summary>
/// ほかのソフトがファイルに書き込んだ評価とキーワードを、登録済みのファイルの評価とタグとして取り込むサービス。
/// </summary>
/// <remarks>
/// 未評価のファイルに評価を付け、付いていないタグを足すだけで、付けてある評価やタグは変えない。そのため、途中で失敗しても、やり直せば続きから取り込める。
/// 元のファイルは書き換えない。
/// </remarks>
/// <param name="dbFactory">DB コンテキストのファクトリー</param>
/// <param name="databaseWriteCoordinator">データベース書き込み直列化サービス</param>
/// <param name="tagsManager">タグマネージャー</param>
/// <param name="annotationReader">評価とキーワードを読み取るサービス</param>
/// <param name="logger">ロガー</param>
/// <param name="cloudOnlyFiles">クラウドにしかないファイルの扱いを決めるクラス（省略時はクラウドにしかないかどうかを確かめない）</param>
[Inject(InjectServiceLifetime.Transient)]
public class AnnotationImportService(
	IDbContextFactory<MediaDeckDbContext> dbFactory,
	IDatabaseWriteCoordinator databaseWriteCoordinator,
	ITagsManager tagsManager,
	IFileAnnotationReader annotationReader,
	ILogger<AnnotationImportService> logger,
	CloudOnlyFilePolicy? cloudOnlyFiles = null) {
	/// <summary>
	/// 進み具合を知らせる間隔。
	/// </summary>
	private static readonly TimeSpan ProgressInterval = TimeSpan.FromMilliseconds(100);

	private readonly IDbContextFactory<MediaDeckDbContext> _dbFactory = dbFactory;
	private readonly IDatabaseWriteCoordinator _databaseWriteCoordinator = databaseWriteCoordinator;
	private readonly ITagsManager _tagsManager = tagsManager;
	private readonly IFileAnnotationReader _annotationReader = annotationReader;
	private readonly ILogger<AnnotationImportService> _logger = logger;
	private readonly CloudOnlyFilePolicy? _cloudOnlyFiles = cloudOnlyFiles;

	/// <summary>
	/// ファイルに書かれた評価とキーワードを調べます。
	/// ライブラリのすべてのファイルを調べるときは、クラウドにしかないファイルを、ダウンロードしてよい設定の場合を除いて調べません。
	/// </summary>
	/// <param name="mediaItemIds">調べるファイルの ID。<c>null</c> の場合はライブラリのすべてのファイル。フォルダグループは調べない</param>
	/// <param name="progress">進み具合の通知先</param>
	/// <param name="cancellationToken">キャンセルトークン</param>
	/// <returns>調べた結果</returns>
	public Task<AnnotationScanResult> ScanAsync(IReadOnlyCollection<long>? mediaItemIds, IProgress<AnnotationScanProgress>? progress = null, CancellationToken cancellationToken = default) {
		// SQLite の問い合わせもファイルの読み取りも、呼び出したスレッドで最後まで実行されるため、UI スレッドを止めないよう別スレッドで行う
		return Task.Run(async () => {
			await using var db = await this._dbFactory.CreateDbContextAsync(cancellationToken);
			var ids = mediaItemIds ?? await db.MediaItems
				.Where(x => x.MediaType != MediaType.FolderGroup)
				.Select(x => x.MediaItemId)
				.ToArrayAsync(cancellationToken);
			progress?.Report(new(0, ids.Count));

			var files = new List<ScannedAnnotations>();
			var scannedCount = 0;
			var failedCount = 0;
			var lastReported = Stopwatch.GetTimestamp();
			foreach (var chunk in ids.Chunk(DatabaseQueryLimits.IdChunkSize)) {
				var items = await db.MediaItems
					.Where(x => chunk.Contains(x.MediaItemId) && x.MediaType != MediaType.FolderGroup)
					.Select(x => new RegisteredFile(new AnnotationTargetFile(x.MediaItemId, x.FilePath, x.ThumbnailFileName, x.ThumbnailSize), x.MediaType, x.Rate, x.MediaItemTags.Select(t => t.TagId).ToArray()))
					.ToArrayAsync(cancellationToken);
				foreach (var item in items) {
					cancellationToken.ThrowIfCancellationRequested();
					if (mediaItemIds is null && this._cloudOnlyFiles?.CanReadInBackground(item.File.FilePath) is false) {
						continue;
					}
					if (this.TryRead(item, out var annotations)) {
						var rate = RateDisplayUtility.IsUnrated(item.Rate) && annotations.Rate is { } value && !RateDisplayUtility.IsUnrated(value) ? annotations.Rate : null;
						if (rate is not null || annotations.Keywords.Count > 0) {
							files.Add(new(item.File, rate, annotations.Keywords, item.TagIds.ToHashSet()));
						}
					} else {
						failedCount++;
					}
					scannedCount++;
					if (Stopwatch.GetElapsedTime(lastReported) >= ProgressInterval) {
						progress?.Report(new(scannedCount, ids.Count));
						lastReported = Stopwatch.GetTimestamp();
					}
				}
			}
			return new AnnotationScanResult(files, scannedCount, failedCount);
		}, cancellationToken);
	}

	/// <summary>
	/// 調べた結果と今あるタグから、ファイルごとに取り込めるものの一覧を作ります。
	/// </summary>
	/// <param name="scan">調べた結果</param>
	/// <returns>取り込めるものがあるファイル</returns>
	public IReadOnlyList<AnnotationImportFile> CreatePreview(AnnotationScanResult scan) {
		ArgumentNullException.ThrowIfNull(scan);
		return new KeywordMatcher(this._tagsManager.Tags).Match(scan.Files);
	}

	/// <summary>
	/// 選んだ評価とタグを取り込みます。調べたあとに付けた評価やタグは変えません。
	/// </summary>
	/// <param name="selections">ファイルごとに取り込むことにした内容</param>
	/// <returns>取り込んだ結果</returns>
	public async Task<AnnotationImportResult> ImportAsync(IReadOnlyCollection<AnnotationImportSelection> selections) {
		ArgumentNullException.ThrowIfNull(selections);
		var ratedFileCount = 0;
		var taggedFileCount = 0;
		var rates = selections.Where(x => x.Rate is not null).ToDictionary(x => x.MediaItemId, x => x.Rate!.Value);
		if (rates.Count > 0) {
			var savedRates = await Task.Run(() => this.SaveRatesAsync(rates));
			ratedFileCount = savedRates.Count;
			FileNotifications.AnnotationsImported.OnNext(new(savedRates, new Dictionary<long, IReadOnlyList<ITagModel>>()));
		}
		var items = new TagImportItemBuilder(this._tagsManager.Tags).Build(selections);
		if (items.Count > 0) {
			var tags = await this._tagsManager.ImportTagsAsync(items);
			taggedFileCount = tags.Count;
			FileNotifications.AnnotationsImported.OnNext(new(new Dictionary<long, int>(), tags));
		}
		return new(ratedFileCount, taggedFileCount);
	}

	/// <summary>
	/// 1 つのファイルの評価とキーワードを読み取ります。
	/// </summary>
	/// <param name="file">ファイル</param>
	/// <param name="annotations">読み取った内容</param>
	/// <returns>読み取れた場合は <c>true</c></returns>
	private bool TryRead(RegisteredFile file, out FileAnnotations annotations) {
		try {
			annotations = this._annotationReader.Read(file.File.FilePath, file.MediaType);
			return true;
		} catch (Exception ex) {
			// 壊れたファイルでは様々な例外になるため、種類によらず読めなかったファイルとして数え、残りを続ける
			this._logger.LogWarning(ex, "Failed to read rating and keywords: {FilePath}", file.File.FilePath);
			annotations = FileAnnotations.Empty;
			return false;
		}
	}

	/// <summary>
	/// 未評価のままのファイルにだけ、評価を保存します。途中で失敗した場合は、どのファイルの評価も変わりません。
	/// </summary>
	/// <param name="rates">ファイルの ID と評価</param>
	/// <returns>保存した、ファイルの ID と評価</returns>
	private Task<Dictionary<long, int>> SaveRatesAsync(IReadOnlyDictionary<long, int> rates) {
		return this._databaseWriteCoordinator.ExecuteAsync(async ct => {
			var saved = new Dictionary<long, int>();
			await using var db = await this._dbFactory.CreateDbContextAsync(ct);
			await using var transaction = await db.Database.BeginTransactionAsync(ct);
			foreach (var group in rates.GroupBy(x => x.Value, x => x.Key)) {
				foreach (var chunk in group.Chunk(DatabaseQueryLimits.IdChunkSize)) {
					var targets = db.MediaItems.Where(x => chunk.Contains(x.MediaItemId) && x.Rate < 1);
					var ids = await targets.Select(x => x.MediaItemId).ToArrayAsync(ct);
					await targets.ExecuteUpdateAsync(x => x.SetProperty(m => m.Rate, group.Key), ct);
					foreach (var id in ids) {
						saved.Add(id, group.Key);
					}
				}
			}
			await transaction.CommitAsync(ct);
			return saved;
		});
	}

	/// <summary>
	/// 調べるファイルの、登録されている内容。
	/// </summary>
	/// <param name="File">ファイル</param>
	/// <param name="MediaType">メディア種別</param>
	/// <param name="Rate">今の評価</param>
	/// <param name="TagIds">付いているタグの ID</param>
	private sealed record RegisteredFile(AnnotationTargetFile File, MediaType MediaType, int Rate, int[] TagIds);
}