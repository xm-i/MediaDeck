using System.Collections.Concurrent;
using System.Globalization;
using ImageMagick;
using MediaDeck.Common.Base;
using MediaDeck.Composition.Stores.Config.Model;
using MediaDeck.MediaItemTypes.Base.Models;
using Microsoft.Extensions.Logging;

namespace MediaDeck.WebViewer.Media;

/// <summary>
/// ブラウザが表示できない形式の画像（HEIC / RAW / PSD / TIFF 等）を JPEG に変換し、一時フォルダーにキャッシュするクラス
/// </summary>
/// <remarks>
/// 同じ画像への要求が重なった場合は 1 回だけ変換し、PC の負荷を抑えるため同時に変換する枚数を制限します。
/// キャッシュはファイルの更新日時とサイズをキーに含めるため、元の画像が更新された場合は作り直します。
/// </remarks>
[Inject(InjectServiceLifetime.Singleton)]
internal sealed class BrowserImageConverter : ServiceBase {
	/// <summary>
	/// 変換後の画像の長辺の上限（px）。スマートフォンでの表示に十分な大きさに抑え、転送量と変換時間を減らす
	/// </summary>
	public const uint MaxLongEdge = 4096;

	/// <summary>
	/// 変換後の JPEG の品質
	/// </summary>
	private const uint JpegQuality = 90;

	/// <summary>
	/// 一時フォルダー内のキャッシュフォルダー名
	/// </summary>
	private const string CacheFolderName = "web-viewer";

	/// <summary>
	/// 同時に変換する枚数の上限
	/// </summary>
	private const int MaxConcurrentConversions = 2;

	private readonly PathConfigModel _pathConfig;
	private readonly ILogger<BrowserImageConverter> _logger;
	private readonly SemaphoreSlim _conversionSlots;
	private readonly ConcurrentDictionary<string, Lazy<Task<string>>> _inProgress = new(StringComparer.OrdinalIgnoreCase);

	/// <summary>
	/// <see cref="BrowserImageConverter"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="pathConfig">パス設定</param>
	/// <param name="logger">ロガー</param>
	public BrowserImageConverter(PathConfigModel pathConfig, ILogger<BrowserImageConverter> logger) {
		this._pathConfig = pathConfig;
		this._logger = logger;
		this._conversionSlots = new SemaphoreSlim(MaxConcurrentConversions, MaxConcurrentConversions).AddTo(this.CompositeDisposable);
	}

	/// <summary>
	/// 変換した画像を保存するフォルダー
	/// </summary>
	public string CacheDirectory {
		get {
			return Path.Combine(this._pathConfig.TemporaryFolderPath.Value, CacheFolderName);
		}
	}

	/// <summary>
	/// ブラウザで表示できる JPEG に変換した画像のパスを取得します。キャッシュがない場合は変換します。
	/// </summary>
	/// <param name="record">変換するメディアアイテム</param>
	/// <param name="cancellationToken">待機をやめるためのキャンセルトークン（変換自体は他の要求のために続ける）</param>
	/// <returns>変換した画像のパス</returns>
	public async Task<string> GetConvertedImagePathAsync(WebViewerMediaRecord record, CancellationToken cancellationToken) {
		var cachePath = Path.Combine(this.CacheDirectory, CreateCacheFileName(record));
		if (File.Exists(cachePath)) {
			return cachePath;
		}

		var conversion = this._inProgress.GetOrAdd(cachePath, path => new Lazy<Task<string>>(() => this.ConvertAsync(record.FilePath, path)));
		try {
			return await conversion.Value.WaitAsync(cancellationToken).ConfigureAwait(false);
		} finally {
			if (conversion.Value.IsCompleted) {
				this._inProgress.TryRemove(new(cachePath, conversion));
			}
		}
	}

	/// <summary>
	/// メモリー上の画像を、ブラウザで表示できる JPEG に変換します。結果はキャッシュしません。
	/// </summary>
	/// <param name="content">元の画像の内容</param>
	/// <param name="cancellationToken">キャンセルトークン</param>
	/// <returns>変換した画像の内容</returns>
	public async Task<byte[]> ConvertAsync(byte[] content, CancellationToken cancellationToken) {
		await this._conversionSlots.WaitAsync(cancellationToken).ConfigureAwait(false);
		try {
			return await Task.Run(() => {
				using var image = new MagickImage(content);
				ConvertToJpeg(image);
				return image.ToByteArray();
			}, cancellationToken).ConfigureAwait(false);
		} finally {
			this._conversionSlots.Release();
		}
	}

	/// <summary>
	/// キャッシュフォルダーを削除します。サーバーの開始・停止時に呼び出します。
	/// </summary>
	public void ClearCache() {
		try {
			if (Directory.Exists(this.CacheDirectory)) {
				Directory.Delete(this.CacheDirectory, true);
			}
		} catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) {
			this._logger.LogWarning(ex, "Web ビューアの画像キャッシュを削除できませんでした。Path={Path}", this.CacheDirectory);
		}
	}

	/// <summary>
	/// キャッシュのファイル名を生成します。元のファイルの更新日時とサイズを含め、更新された場合に別のファイル名になるようにします。
	/// </summary>
	/// <param name="record">メディアアイテム</param>
	/// <returns>ファイル名</returns>
	internal static string CreateCacheFileName(WebViewerMediaRecord record) {
		return string.Create(CultureInfo.InvariantCulture, $"{record.Id}-{record.ModifiedTime.Ticks:x}-{record.FileSize:x}.jpg");
	}

	/// <summary>
	/// 画像を、向きを直して大きすぎる場合は縮め、JPEG で書き出すように設定します。
	/// </summary>
	/// <param name="image">画像</param>
	private static void ConvertToJpeg(MagickImage image) {
		image.AutoOrient();
		image.Resize(new MagickGeometry(MaxLongEdge, MaxLongEdge) {
			Greater = true
		});
		image.Quality = JpegQuality;
		image.Format = MagickFormat.Jpg;
	}

	/// <summary>
	/// 画像を JPEG に変換して保存します。
	/// </summary>
	/// <param name="sourcePath">元の画像のパス</param>
	/// <param name="cachePath">保存先のパス</param>
	/// <returns>保存先のパス</returns>
	private async Task<string> ConvertAsync(string sourcePath, string cachePath) {
		await this._conversionSlots.WaitAsync().ConfigureAwait(false);
		try {
			return await Task.Run(() => {
				if (File.Exists(cachePath)) {
					return cachePath;
				}
				Directory.CreateDirectory(Path.GetDirectoryName(cachePath)!);
				// 書き込み途中のファイルを配信しないよう、別名で書いてから置き換える
				var temporaryPath = $"{cachePath}.{Guid.NewGuid():N}.tmp";
				try {
					using (var image = ImageFileReader.Open(sourcePath, MaxLongEdge)) {
						ConvertToJpeg(image);
						image.Write(temporaryPath);
					}
					File.Move(temporaryPath, cachePath, true);
				} finally {
					File.Delete(temporaryPath);
				}
				return cachePath;
			}).ConfigureAwait(false);
		} finally {
			this._conversionSlots.Release();
		}
	}
}