using System.Diagnostics;
using System.Text.RegularExpressions;
using MediaDeck.Common.Base;
using MediaDeck.Composition.Constants;
using MediaDeck.Composition.Database;
using MediaDeck.Composition.Stores.Config.Model;
using Microsoft.Extensions.Logging;

namespace MediaDeck.Core.Services.ThumbnailFolder;

/// <summary>
/// どの登録からも使われずに残っているサムネイルのファイルを、探して削除するサービス。
/// </summary>
[Inject(InjectServiceLifetime.Singleton)]
public partial class UnusedThumbnailService : ServiceBase {
	/// <summary>
	/// サムネイルのフォルダのたどり方。いちばん深い <c>large/サイズ/ab</c> より下は見ない。
	/// </summary>
	private static readonly EnumerationOptions ThumbnailEnumerationOptions = new() {
		RecurseSubdirectories = true,
		MaxRecursionDepth = 3
	};

	private readonly IDbContextFactory<MediaDeckDbContext> _dbFactory;
	private readonly PathConfigModel _pathConfig;
	private readonly ILogger<UnusedThumbnailService> _logger;
	private readonly DateTime _appStartedAtUtc;

	/// <summary>
	/// <see cref="UnusedThumbnailService"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="dbFactory">データベースコンテキストファクトリー。</param>
	/// <param name="pathConfig">パスの設定。</param>
	/// <param name="logger">ロガー。</param>
	public UnusedThumbnailService(IDbContextFactory<MediaDeckDbContext> dbFactory, PathConfigModel pathConfig, ILogger<UnusedThumbnailService> logger)
		: this(dbFactory, pathConfig, logger, GetProcessStartTimeUtc()) {
	}

	/// <summary>
	/// アプリの起動日時を指定して <see cref="UnusedThumbnailService"/> クラスの新しいインスタンスを初期化します（テスト用）。
	/// </summary>
	/// <param name="dbFactory">データベースコンテキストファクトリー。</param>
	/// <param name="pathConfig">パスの設定。</param>
	/// <param name="logger">ロガー。</param>
	/// <param name="appStartedAtUtc">アプリの起動日時（UTC）。</param>
	internal UnusedThumbnailService(IDbContextFactory<MediaDeckDbContext> dbFactory, PathConfigModel pathConfig, ILogger<UnusedThumbnailService> logger, DateTime appStartedAtUtc) {
		this._dbFactory = dbFactory;
		this._pathConfig = pathConfig;
		this._logger = logger;
		this._appStartedAtUtc = appStartedAtUtc;
	}

	/// <summary>
	/// 使われていないサムネイルを探します。アプリが付ける名前のファイルだけを対象にします。
	/// </summary>
	/// <param name="cancellationToken">キャンセルトークン。</param>
	/// <returns>使われていないサムネイル。</returns>
	public Task<IReadOnlyList<UnusedThumbnail>> FindAsync(CancellationToken cancellationToken = default) {
		return Task.Run<IReadOnlyList<UnusedThumbnail>>(async () => {
			var root = this._pathConfig.ThumbnailFolderPath.Value;
			if (!Directory.Exists(root)) {
				return [];
			}
			var usedPaths = await this.GetUsedPathsAsync(cancellationToken).ConfigureAwait(false);
			var unused = new List<UnusedThumbnail>();
			foreach (var file in new DirectoryInfo(root).EnumerateFiles("*", ThumbnailEnumerationOptions)) {
				cancellationToken.ThrowIfCancellationRequested();
				var relativePath = NormalizeSeparator(Path.GetRelativePath(root, file.FullName));
				if (ThumbnailPathRegex().IsMatch(relativePath) && !usedPaths.Contains(relativePath) && this.IsCreatedBeforeAppStart(file)) {
					unused.Add(new(relativePath, file.Length));
				}
			}
			return unused;
		}, cancellationToken);
	}

	/// <summary>
	/// 見つけたサムネイルを、ごみ箱に入れずに削除します。見つけたあとに使われるようになったものは残します。
	/// </summary>
	/// <param name="thumbnails"><see cref="FindAsync"/> で見つけたサムネイル。</param>
	/// <returns>すべて削除できた場合は <c>true</c>。削除できないファイルがあった場合は <c>false</c>。</returns>
	public Task<bool> DeleteAsync(IReadOnlyList<UnusedThumbnail> thumbnails) {
		ArgumentNullException.ThrowIfNull(thumbnails);
		return Task.Run(async () => {
			var root = this._pathConfig.ThumbnailFolderPath.Value;
			var usedPaths = await this.GetUsedPathsAsync(CancellationToken.None).ConfigureAwait(false);
			var failedCount = 0;
			Exception? lastError = null;
			foreach (var thumbnail in thumbnails.Where(x => !usedPaths.Contains(x.RelativePath))) {
				try {
					var file = new FileInfo(Path.Combine(root, thumbnail.RelativePath));
					if (file.Exists && this.IsCreatedBeforeAppStart(file)) {
						file.Delete();
					}
				} catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) {
					failedCount++;
					lastError = ex;
				}
			}
			this._logger.LogInformation("未使用のサムネイルを削除しました。Count={Count}, FailedCount={FailedCount}", thumbnails.Count, failedCount);
			if (lastError is not null) {
				this._logger.LogWarning(lastError, "削除できないサムネイルがありました。FailedCount={FailedCount}", failedCount);
			}
			return failedCount == 0;
		});
	}

	/// <summary>
	/// 登録済みのファイルが使っているサムネイルの相対パスを、大小ともすべて読み込みます。
	/// </summary>
	/// <param name="cancellationToken">キャンセルトークン。</param>
	/// <returns>サムネイルのフォルダからの相対パス。</returns>
	private async Task<HashSet<string>> GetUsedPathsAsync(CancellationToken cancellationToken) {
		await using var db = await this._dbFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
		var rows = db.MediaItems
			.Where(x => x.ThumbnailFileName != null)
			.Select(x => new { x.ThumbnailFileName, x.ThumbnailSize, x.LargeThumbnailSize })
			.AsAsyncEnumerable();
		var paths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
		await foreach (var row in rows.WithCancellation(cancellationToken).ConfigureAwait(false)) {
			paths.Add(NormalizeSeparator($"{row.ThumbnailSize}/{row.ThumbnailFileName}"));
			if (row.LargeThumbnailSize is { } largeSize) {
				paths.Add(NormalizeSeparator($"{FilePathConstants.LargeThumbnailFolderName}/{largeSize}/{row.ThumbnailFileName}"));
			}
		}
		return paths;
	}

	/// <summary>
	/// アプリの起動より前に作られたファイルかどうかを調べます。
	/// 起動後に作られたものは、登録の途中でまだデータベースに保存されていないことがあるため、対象にしません。
	/// </summary>
	/// <param name="file">調べるファイル。</param>
	/// <returns>起動より前に作られた場合は <c>true</c>。</returns>
	private bool IsCreatedBeforeAppStart(FileInfo file) {
		// フォルダグループのサムネイルはコピーして作るため、更新日時は元のファイルの古い日時のままになる。作成日時も確かめる
		return file.LastWriteTimeUtc < this._appStartedAtUtc && file.CreationTimeUtc < this._appStartedAtUtc;
	}

	/// <summary>
	/// このアプリの起動日時を取得します。
	/// </summary>
	/// <returns>起動日時（UTC）。</returns>
	private static DateTime GetProcessStartTimeUtc() {
		using var process = Process.GetCurrentProcess();
		return process.StartTime.ToUniversalTime();
	}

	/// <summary>
	/// パスの区切りを <c>/</c> に揃えます。
	/// </summary>
	/// <param name="path">パス。</param>
	/// <returns>区切りを揃えたパス。</returns>
	private static string NormalizeSeparator(string path) {
		return path.Replace('\\', '/');
	}

	/// <summary>
	/// アプリが付けるサムネイルの相対パス（<c>300/ab/….jpg</c>、<c>large/1920/ab/….jpg</c>）と、その書きかけの一時ファイルに一致する正規表現。
	/// </summary>
	/// <returns>正規表現。</returns>
	[GeneratedRegex(@"\A(?:large/)?[0-9]+/[0-9a-f]{2}/[0-9a-f]{30}(?:-alpha)?\.(?:jpg|webp)(?:\.[0-9a-f]{32}\.tmp)?\z", RegexOptions.CultureInvariant)]
	private static partial Regex ThumbnailPathRegex();
}