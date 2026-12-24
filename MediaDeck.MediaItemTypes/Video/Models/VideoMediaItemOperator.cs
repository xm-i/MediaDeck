using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using FFMpegCore;
using FFMpegCore.Exceptions;
using MediaDeck.Common.Utilities;
using MediaDeck.Composition.Database;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces.MediaItemTypes.Models;
using MediaDeck.Composition.Stores.Config.Model;
using MediaDeck.Composition.Tables;
using MediaDeck.Composition.Tables.Metadata;
using MediaDeck.MediaItemTypes.Base.Models;
using MediaDeck.MediaItemTypes.Video.Utils;
using Microsoft.Extensions.Logging;

namespace MediaDeck.MediaItemTypes.Video.Models;

/// <summary>
/// 動画メディアアイテムの操作クラス
/// </summary>
[Inject(InjectServiceLifetime.Transient)]
public class VideoMediaItemOperator : BaseMediaItemOperator {
	/// <summary>
	/// ffprobe による動画解析のタイムアウト時間。
	/// 壊れたファイルやネットワーク上のファイルで ffprobe が応答しなくなっても、登録処理全体が止まらないようにします。
	/// </summary>
	public static readonly TimeSpan ProbeTimeout = TimeSpan.FromMinutes(1);

	/// <summary>
	/// ffmpeg によるサムネイル用フレーム抽出のタイムアウト時間。
	/// </summary>
	public static readonly TimeSpan SnapshotTimeout = TimeSpan.FromMinutes(2);

	private readonly ConfigModel _config;
	private readonly IFilePathService _filePathService;
	private readonly ILogger<VideoMediaItemOperator> _logger;

	/// <inheritdoc />
	protected override IFilePathService? FilePathService {
		get {
			return this._filePathService;
		}
	}

	/// <summary>
	/// コンストラクタ
	/// </summary>
	/// <param name="filePathService">ファイルパスサービス</param>
	/// <param name="logger">ロガー</param>
	/// <param name="config">設定モデル</param>
	/// <param name="dbFactory">DbContextファクトリ</param>
	/// <param name="updateFileHashBackgroundService">ハッシュ更新サービス</param>
	/// <param name="databaseWriteCoordinator">データベース書き込みコーディネーター</param>
	public VideoMediaItemOperator(
		IFilePathService filePathService,
		ILogger<VideoMediaItemOperator> logger,
		ConfigModel config,
		IDbContextFactory<MediaDeckDbContext> dbFactory,
		IFileHashUpdaterService updateFileHashBackgroundService,
		IDatabaseWriteCoordinator databaseWriteCoordinator)
		: base(dbFactory, updateFileHashBackgroundService, databaseWriteCoordinator, MediaType.Video) {
		this._config = config;
		this._filePathService = filePathService;
		this._logger = logger;
	}

	/// <inheritdoc />
	protected override ILogger Logger {
		get {
			return this._logger;
		}
	}

	/// <summary>
	/// 登録時に既定でサムネイルにするフレームの再生位置を求めます（全体の長さの 20% の位置）。
	/// </summary>
	/// <param name="duration">動画の長さ。</param>
	/// <returns>サムネイルにするフレームの再生位置。</returns>
	public static TimeSpan GetDefaultThumbnailTime(TimeSpan duration) {
		return duration / 5;
	}

	/// <summary>
	/// 動画の長さを求めます。
	/// </summary>
	/// <param name="filePath">動画ファイルパス</param>
	/// <param name="cancellationToken">キャンセルトークン</param>
	/// <returns>動画の長さ</returns>
	/// <exception cref="TimeoutException">ffprobe が時間内に応答しなかった場合。</exception>
	public virtual async Task<TimeSpan> GetDurationAsync(string filePath, CancellationToken cancellationToken = default) {
		var metadata = await AnalyseWithTimeoutAsync(filePath, cancellationToken).ConfigureAwait(false);
		return metadata.Duration;
	}

	/// <summary>
	/// メディアアイテムをDBに登録します。
	/// </summary>
	/// <param name="filePath">対象ファイルパス</param>
	/// <param name="cancellationToken">キャンセルトークン</param>
	/// <returns>登録されたメディアアイテム</returns>
	/// <exception cref="TimeoutException">ffprobe が <see cref="ProbeTimeout"/> 以内に応答しなかった場合。</exception>
	public override async Task<MediaItem?> RegisterMediaItemAsync(string filePath, CancellationToken cancellationToken = default) {
		if (await this.IsRegisteredAsync(filePath, cancellationToken)) {
			return null;
		}

		var analysis = await this.AnalyzeMediaItemAsync(filePath, createThumbnail: true, cancellationToken);
		return analysis is null ? null : await this.RegisterFromAnalysisAsync(filePath, analysis);
	}

	/// <inheritdoc />
	protected override async Task<MediaItemAnalysisResult?> AnalyzeMediaItemAsync(string filePath, bool createThumbnail, CancellationToken cancellationToken) {
		if (!File.Exists(filePath)) {
			throw new FileNotFoundException("Video file not found.", filePath);
		}
		// 他プロセスが書き込みロック中（共有違反）の場合は ffprobe 起動前に検知してリトライ可能にする
		using (File.Open(filePath, FileMode.Open, FileAccess.Read, FileShare.Read)) {
		}

		var metadata = await AnalyseWithTimeoutAsync(filePath, cancellationToken);
		if (metadata.PrimaryVideoStream is null && metadata.PrimaryAudioStream is null) {
			throw new InvalidDataException("No video or audio stream found.");
		}

		var displaySize = GetDisplaySize(metadata.PrimaryVideoStream);
		string? thumbRelativePath = null;
		int? largeThumbSize = null;
		double? thumbnailTime = null;
		if (createThumbnail && metadata.PrimaryVideoStream is not null) {
			try {
				var candidateRelativePath = this._filePathService.GetThumbnailRelativeFilePath();
				var thumbPath = this._filePathService.GetThumbnailAbsoluteFilePath(candidateRelativePath);
				int? largeMaxSize = this._config.ThumbnailConfig.CreateLargeThumbnail.Value
					? this._config.ThumbnailConfig.LargeThumbnailSize.Value
					: null;
				var snapshotTime = GetDefaultThumbnailTime(metadata.Duration);
				var thumbnails = await this.CreateThumbnailsAsync(
					filePath,
					displaySize.Width,
					displaySize.Height,
					this._config.ThumbnailConfig.ThumbnailSize.Value,
					largeMaxSize,
					snapshotTime,
					cancellationToken);
				new FileInfo(thumbPath).Directory?.Create();
				await SafeFileUtility.WriteAllBytesAtomicAsync(thumbPath, thumbnails.Small, cancellationToken);
				if (thumbnails.Large != null && largeMaxSize is { } ls) {
					var largeThumbPath = this._filePathService.GetLargeThumbnailAbsoluteFilePath(candidateRelativePath);
					new FileInfo(largeThumbPath).Directory?.Create();
					await SafeFileUtility.WriteAllBytesAtomicAsync(largeThumbPath, thumbnails.Large, cancellationToken);
					largeThumbSize = ls;
				}
				thumbRelativePath = candidateRelativePath;
				thumbnailTime = snapshotTime.TotalSeconds;
			} catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) {
				throw;
			} catch (Exception ex) {
				this._logger.LogError(ex, "Failed to create video thumbnail for file {FilePath}", filePath);
				thumbRelativePath = null;
				largeThumbSize = null;
				thumbnailTime = null;
			}
		}

		var location = GetLocation(metadata);
		return new MediaItemAnalysisResult {
			ThumbnailFileName = thumbRelativePath,
			ThumbnailSize = createThumbnail ? this._config.ThumbnailConfig.ThumbnailSize.Value : 0,
			LargeThumbnailSize = largeThumbSize,
			IsAutoGeneratedThumbnail = true,
			Width = displaySize.Width,
			Height = displaySize.Height,
			Latitude = location?.Latitude,
			Longitude = location?.Longitude,
			Altitude = location?.Altitude,
			VideoFile = new() {
				Duration = Math.Max(metadata.Duration.TotalSeconds, metadata.PrimaryVideoStream?.Duration.TotalSeconds ?? 0),
				Rotation = metadata.PrimaryVideoStream?.Rotation,
				ThumbnailTime = thumbnailTime
			},
			Metadata = new() {
				Entries = this.CreateEntries(metadata)
			},
			ApplyCaptureInfo = true
		};
	}

	/// <summary>
	/// 動画ファイルを再解析してメタデータを更新します。解析に失敗またはタイムアウトした場合はログ出力のみ行います。
	/// </summary>
	/// <param name="mediaItem">更新対象のメディアアイテム</param>
	/// <param name="cancellationToken">キャンセルトークン</param>
	public override async Task UpdateMetadata(MediaItem mediaItem, CancellationToken cancellationToken = default) {
		try {
			var metadata = await AnalyseWithTimeoutAsync(mediaItem.FilePath, cancellationToken);
			mediaItem.Metadata = new() {
				Entries = this.CreateEntries(metadata)
			};
			MediaCaptureInfoReader.ApplyTo(mediaItem);
			(mediaItem.Width, mediaItem.Height) = GetDisplaySize(metadata.PrimaryVideoStream);
			var duration = Math.Max(metadata.Duration.TotalSeconds, metadata.PrimaryVideoStream?.Duration.TotalSeconds ?? 0);
			var rotation = metadata.PrimaryVideoStream?.Rotation;
			// サムネイルは作り直していないため、記録済みのサムネイルの再生位置は引き継ぐ
			if (mediaItem.VideoFile is { } videoFile) {
				videoFile.Duration = duration;
				videoFile.Rotation = rotation;
			} else {
				mediaItem.VideoFile = new() {
					Duration = duration,
					Rotation = rotation
				};
			}
		} catch (Exception ex) when (cancellationToken.IsCancellationRequested) {
			// 停止要求で ffprobe を中断した場合は、種類によらずキャンセルとして扱う
			throw new OperationCanceledException("動画の解析がキャンセルされました。", ex, cancellationToken);
		} catch (Exception ex) when (ex is FFMpegException or TimeoutException) {
			this._logger.LogError(ex, "Failed to analyze video metadata for file {FilePath}", mediaItem.FilePath);
		}
	}

	/// <summary>
	/// <see cref="ProbeTimeout"/> を上限として ffprobe で動画を解析します。
	/// </summary>
	/// <param name="filePath">動画ファイルパス</param>
	/// <param name="cancellationToken">キャンセルトークン</param>
	/// <returns>解析結果</returns>
	/// <exception cref="TimeoutException">ffprobe が時間内に応答しなかった場合。</exception>
	private static Task<IMediaAnalysis> AnalyseWithTimeoutAsync(string filePath, CancellationToken cancellationToken) {
		return TimeoutUtility.RunAsync(
			token => FFProbe.AnalyseAsync(filePath, cancellationToken: token),
			ProbeTimeout,
			$"ffprobe ({filePath})",
			cancellationToken);
	}

	/// <summary>
	/// <see cref="SnapshotTimeout"/> を上限として ffmpeg で指定位置のフレームを画像として抽出します。
	/// <c>FFMpeg.Snapshot(string, ...)</c> は内部で同期的に ffprobe を実行しタイムアウトできないため、
	/// 先にタイムアウト付きで解析した結果を渡すオーバーロードを使用します。
	/// </summary>
	/// <param name="filePath">動画ファイルパス</param>
	/// <param name="outputPath">出力画像パス</param>
	/// <param name="size">出力サイズ</param>
	/// <param name="time">抽出位置</param>
	/// <param name="cancellationToken">キャンセルトークン</param>
	/// <exception cref="TimeoutException">ffprobe または ffmpeg が時間内に完了しなかった場合。</exception>
	private static async Task SnapshotWithTimeoutAsync(string filePath, string outputPath, Size? size, TimeSpan time, CancellationToken cancellationToken) {
		var source = await AnalyseWithTimeoutAsync(filePath, cancellationToken).ConfigureAwait(false);
		await TimeoutUtility.RunAsync(
			token => FFMpeg.Snapshot(source, outputPath, size, time).ProcessAsynchronously(cancellationToken: token),
			SnapshotTimeout,
			$"ffmpeg snapshot ({filePath})",
			cancellationToken).ConfigureAwait(false);
	}

	/// <summary>
	/// 解析結果からメタデータエントリを作成する
	/// </summary>
	/// <param name="mediaAnalysis">解析結果</param>
	/// <returns>メタデータエントリリスト</returns>
	private List<MediaMetadataEntry> CreateEntries(IMediaAnalysis mediaAnalysis) {
		var entries = new List<MediaMetadataEntry>();

		// フォーマットタグ（タイトル、作成日時など）を抽出
		if (mediaAnalysis.Format.Tags != null) {
			foreach (var tag in mediaAnalysis.Format.Tags) {
				entries.Add(new MediaMetadataEntry {
					Key = tag.Key,
					Value = tag.Value
				});
			}
		}

		// ビデオストリームのタグを抽出（重複は避ける）
		if (mediaAnalysis.PrimaryVideoStream?.Tags != null) {
			foreach (var tag in mediaAnalysis.PrimaryVideoStream.Tags) {
				if (!entries.Any(x => x.Key == tag.Key)) {
					entries.Add(new MediaMetadataEntry {
						Key = tag.Key,
						Value = tag.Value
					});
				}
			}
		}

		// オーディオストリームのタグを抽出（重複は避ける）
		if (mediaAnalysis.PrimaryAudioStream?.Tags != null) {
			foreach (var tag in mediaAnalysis.PrimaryAudioStream.Tags) {
				if (!entries.Any(x => x.Key == tag.Key)) {
					entries.Add(new MediaMetadataEntry {
						Key = tag.Key,
						Value = tag.Value
					});
				}
			}
		}

		// 技術的な情報を追加（タグに存在しない場合のみ）
		AddEntryIfNotNull(entries, "Format", mediaAnalysis.Format.FormatName);
		AddEntryIfNotNull(entries, "Duration", VideoMetadataFormatter.FormatDuration(mediaAnalysis.Duration));
		AddEntryIfNotNull(entries, "BitRate", $"{mediaAnalysis.Format.BitRate / 1000} kbps");

		if (mediaAnalysis.PrimaryVideoStream is { } video) {
			AddEntryIfNotNull(entries, "VideoCodec", video.CodecName);
			AddEntryIfNotNull(entries, "Resolution", $"{video.Width}x{video.Height}");
			// データベースに保存する値のため、スキャン時の地域設定に左右されないよう小数点を「.」にする
			AddEntryIfNotNull(entries, "FrameRate", string.Create(CultureInfo.InvariantCulture, $"{video.AverageFrameRate} fps"));
		}

		if (mediaAnalysis.PrimaryAudioStream is { } audio) {
			AddEntryIfNotNull(entries, "AudioCodec", audio.CodecName);
			AddEntryIfNotNull(entries, "Channels", audio.Channels.ToString());
		}

		// 字幕ストリームの情報を抽出
		if (mediaAnalysis.SubtitleStreams != null && mediaAnalysis.SubtitleStreams.Count > 0) {
			AddEntryIfNotNull(entries, "SubtitleCount", mediaAnalysis.SubtitleStreams.Count.ToString());
			for (int i = 0; i < mediaAnalysis.SubtitleStreams.Count; i++) {
				var subtitle = mediaAnalysis.SubtitleStreams[i];
				var lang = subtitle.Language ?? subtitle.Tags?.FirstOrDefault(x => x.Key.Equals("language", StringComparison.OrdinalIgnoreCase)).Value;
				var codec = subtitle.CodecName;
				var key = $"Subtitle {i + 1}";
				var value = string.IsNullOrEmpty(lang) ? codec : $"{codec} ({lang})";
				AddEntryIfNotNull(entries, key, value);

				// 字幕個別のタグも追加
				if (subtitle.Tags != null) {
					foreach (var tag in subtitle.Tags) {
						if (!entries.Any(x => x.Key == tag.Key)) {
							entries.Add(new MediaMetadataEntry {
								Key = $"{key} {tag.Key}",
								Value = tag.Value
							});
						}
					}
				}
			}
		}

		return entries;
	}

	/// <summary>
	/// キーが存在しない場合のみ、メタデータエントリを追加する
	/// </summary>
	private static void AddEntryIfNotNull(List<MediaMetadataEntry> entries, string key, string? value) {
		if (!string.IsNullOrEmpty(value) && !entries.Any(x => x.Key == key)) {
			entries.Add(new MediaMetadataEntry {
				Key = key,
				Value = value
			});
		}
	}

	/// <summary>
	/// サムネイル作成
	/// </summary>
	/// <param name="fileModel">動画ファイル</param>
	/// <param name="width">サムネイル幅</param>
	/// <param name="height">サムネイル高さ</param>
	/// <param name="time">時間指定</param>
	/// <returns>作成されたサムネイルファイル名</returns>
	public byte[] CreateThumbnail(IMediaItemModel fileModel, int width, int height, TimeSpan time) {
		var metadata = FFProbe.Analyse(fileModel.FilePath);
		if (metadata.PrimaryVideoStream is not { } videoStream) {
			throw new Exception("PrimaryVideoStream is null");
		}
		var displaySize = GetDisplaySize(videoStream);
		return this.CreateThumbnail(fileModel.FilePath, displaySize.Width, displaySize.Height, width, height, time);
	}

	/// <summary>
	/// サムネイル作成
	/// </summary>
	/// <param name="filePath">動画ファイルパス</param>
	/// <param name="originalWidth">元動画幅</param>
	/// <param name="originalHeight">元動画高さ</param>
	/// <param name="width">サムネイル幅</param>
	/// <param name="height">サムネイル高さ</param>
	/// <param name="time">時間指定</param>
	/// <returns>作成されたサムネイルファイル名</returns>
	public byte[] CreateThumbnail(string filePath, int originalWidth, int originalHeight, int width, int height, TimeSpan time) {
		if (VideoMetadataFormatter.IsWidthConstrained(originalWidth, originalHeight, width, height)) {
			height = -1;
		} else {
			width = -1;
		}

		var uuid = Guid.NewGuid();
		var temporaryThumbPath = Path.Combine(this._config.PathConfig.TemporaryFolderPath.Value, $"{uuid}.png");
		try {
			FFMpeg.Snapshot(filePath, temporaryThumbPath, new Size(width, height), time).ProcessSynchronously();
			return File.ReadAllBytes(temporaryThumbPath);
		} finally {
			// 抽出や読み込みに失敗しても一時ファイルを残さない
			if (File.Exists(temporaryThumbPath)) {
				File.Delete(temporaryThumbPath);
			}
		}
	}

	/// <summary>
	/// サムネイルを非同期に作成します。
	/// </summary>
	/// <param name="fileModel">動画ファイル</param>
	/// <param name="width">サムネイル幅</param>
	/// <param name="height">サムネイル高さ</param>
	/// <param name="time">時間指定</param>
	/// <param name="cancellationToken">キャンセレーショントークン</param>
	/// <returns>作成されたサムネイルバイナリ</returns>
	public async Task<byte[]> CreateThumbnailAsync(IMediaItemModel fileModel, int width, int height, TimeSpan time, CancellationToken cancellationToken = default) {
		var metadata = await AnalyseWithTimeoutAsync(fileModel.FilePath, cancellationToken).ConfigureAwait(false);
		if (metadata.PrimaryVideoStream is not { } videoStream) {
			throw new InvalidOperationException("PrimaryVideoStream is null");
		}
		var displaySize = GetDisplaySize(videoStream);
		return await this.CreateThumbnailAsync(fileModel.FilePath, displaySize.Width, displaySize.Height, width, height, time, cancellationToken).ConfigureAwait(false);
	}

	/// <summary>
	/// サムネイルを非同期に作成します。
	/// </summary>
	/// <param name="filePath">動画ファイルパス</param>
	/// <param name="originalWidth">元動画幅</param>
	/// <param name="originalHeight">元動画高さ</param>
	/// <param name="width">サムネイル幅</param>
	/// <param name="height">サムネイル高さ</param>
	/// <param name="time">時間指定</param>
	/// <param name="cancellationToken">キャンセレーショントークン</param>
	/// <returns>作成されたサムネイルバイナリ</returns>
	public async Task<byte[]> CreateThumbnailAsync(string filePath, int originalWidth, int originalHeight, int width, int height, TimeSpan time, CancellationToken cancellationToken = default) {
		if (VideoMetadataFormatter.IsWidthConstrained(originalWidth, originalHeight, width, height)) {
			height = -1;
		} else {
			width = -1;
		}

		var uuid = Guid.NewGuid();
		var temporaryThumbPath = Path.Combine(this._config.PathConfig.TemporaryFolderPath.Value, $"{uuid}.png");
		try {
			await SnapshotWithTimeoutAsync(filePath, temporaryThumbPath, new Size(width, height), time, cancellationToken).ConfigureAwait(false);
			var binary = await File.ReadAllBytesAsync(temporaryThumbPath, cancellationToken).ConfigureAwait(false);
			return binary;
		} finally {
			if (File.Exists(temporaryThumbPath)) {
				File.Delete(temporaryThumbPath);
			}
		}
	}

	/// <summary>
	/// 小さいサムネイルおよび（指定時）大きいサムネイルを 1 回のフレーム抽出で非同期に作成します。
	/// </summary>
	/// <param name="fileModel">動画ファイル。</param>
	/// <param name="smallSize">小さいサムネイルの長辺サイズ。</param>
	/// <param name="largeMaxSize">大きいサムネイルの長辺上限サイズ。生成しない場合は null。</param>
	/// <param name="time">抽出時間位置。</param>
	/// <param name="cancellationToken">キャンセレーショントークン。</param>
	/// <returns>生成結果。</returns>
	public virtual async Task<ThumbnailGenerationResult> CreateThumbnailsAsync(IMediaItemModel fileModel, int smallSize, int? largeMaxSize, TimeSpan time, CancellationToken cancellationToken = default) {
		if (largeMaxSize is null) {
			var smallBytes = await this.CreateThumbnailAsync(fileModel, smallSize, smallSize, time, cancellationToken).ConfigureAwait(false);
			return new(smallBytes, null);
		}
		var metadata = await AnalyseWithTimeoutAsync(fileModel.FilePath, cancellationToken).ConfigureAwait(false);
		if (metadata.PrimaryVideoStream is not { } videoStream) {
			throw new InvalidOperationException("PrimaryVideoStream is null");
		}
		var displaySize = GetDisplaySize(videoStream);
		return await this.CreateThumbnailsAsync(
			fileModel.FilePath,
			displaySize.Width,
			displaySize.Height,
			smallSize,
			largeMaxSize,
			time,
			cancellationToken).ConfigureAwait(false);
	}

	/// <summary>
	/// 小さいサムネイルおよび（指定時）大きいサムネイルを 1 回のフレーム抽出で非同期に作成します。
	/// </summary>
	/// <param name="filePath">動画ファイルパス。</param>
	/// <param name="originalWidth">元動画幅。</param>
	/// <param name="originalHeight">元動画高さ。</param>
	/// <param name="smallSize">小さいサムネイルの長辺サイズ。</param>
	/// <param name="largeMaxSize">大きいサムネイルの長辺上限サイズ。生成しない場合は null。</param>
	/// <param name="time">抽出時間位置。</param>
	/// <param name="cancellationToken">キャンセレーショントークン。</param>
	/// <returns>生成結果。</returns>
	public async Task<ThumbnailGenerationResult> CreateThumbnailsAsync(string filePath, int originalWidth, int originalHeight, int smallSize, int? largeMaxSize, TimeSpan time, CancellationToken cancellationToken = default) {
		if (largeMaxSize is not { } maxSize) {
			var smallBytes = await this.CreateThumbnailAsync(filePath, originalWidth, originalHeight, smallSize, smallSize, time, cancellationToken).ConfigureAwait(false);
			return new(smallBytes, null);
		}

		var captureSize = CalculateLargeCaptureSize(originalWidth, originalHeight, maxSize);
		var uuid = Guid.NewGuid();
		var temporaryThumbPath = Path.Combine(this._config.PathConfig.TemporaryFolderPath.Value, $"{uuid}.png");
		Directory.CreateDirectory(this._config.PathConfig.TemporaryFolderPath.Value);
		try {
			await SnapshotWithTimeoutAsync(filePath, temporaryThumbPath, captureSize, time, cancellationToken).ConfigureAwait(false);
			var rawBytes = await File.ReadAllBytesAsync(temporaryThumbPath, cancellationToken).ConfigureAwait(false);
			return ThumbnailImageUtility.CreateThumbnailsFromBytes(rawBytes, (uint)smallSize, (uint)maxSize);
		} finally {
			if (File.Exists(temporaryThumbPath)) {
				File.Delete(temporaryThumbPath);
			}
		}
	}

	/// <summary>
	/// 大きいサムネイル抽出時の FFmpeg キャプチャサイズを算出します（元動画より大きくしない）。
	/// </summary>
	private static Size? CalculateLargeCaptureSize(int originalWidth, int originalHeight, int maxSize) {
		if (originalWidth <= 0 || originalHeight <= 0) {
			return new Size(maxSize, -1);
		}
		if (Math.Max(originalWidth, originalHeight) <= maxSize) {
			return null;
		}
		if ((double)originalWidth / maxSize > (double)originalHeight / maxSize) {
			return new Size(maxSize, -1);
		}
		return new Size(-1, maxSize);
	}

	/// <summary>
	/// 回転情報を反映した、表示したときの幅と高さを取得します。
	/// </summary>
	/// <param name="video">映像ストリーム。映像がない場合は null</param>
	/// <returns>幅と高さ。不明な場合は 0</returns>
	private static (int Width, int Height) GetDisplaySize(VideoStream? video) {
		return VideoMetadataFormatter.GetDisplaySize(video?.Width, video?.Height, video?.Rotation);
	}

	/// <summary>
	/// 位置情報取得
	/// </summary>
	/// <param name="mediaAnalysis">解析結果</param>
	/// <returns>位置情報</returns>
	private static (double Latitude, double Longitude, double? Altitude)? GetLocation(IMediaAnalysis mediaAnalysis) {
		return VideoMetadataFormatter.FindLocation(mediaAnalysis.PrimaryVideoStream?.Tags, mediaAnalysis.Format.Tags);
	}
}