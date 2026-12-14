using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using MediaDeck.Common.Base;
using MediaDeck.Composition.Interfaces;
using MediaDeck.Composition.Interfaces.Services;
using MediaDeck.Composition.Objects;
using Microsoft.Extensions.Logging;
using Windows.ApplicationModel.DataTransfer;
using Windows.Graphics.Imaging;
using Windows.Storage;
using Windows.Storage.Streams;

namespace MediaDeck.Services;

/// <summary>
/// Windows の <see cref="Clipboard"/> API を用いて <see cref="IClipboardService"/> を実装するサービス。
/// </summary>
/// <param name="logger">ロガー。</param>
/// <param name="notificationService">コピーに失敗したことを利用者に知らせる通知サービス。</param>
/// <param name="stringProvider">文字列リソース。</param>
[Inject(InjectServiceLifetime.Singleton, typeof(IClipboardService))]
public class ClipboardService(
	ILogger<ClipboardService> logger,
	IAppNotificationService notificationService,
	IStringProvider stringProvider) : ServiceBase, IClipboardService {
	private readonly ILogger<ClipboardService> _logger = logger;
	private readonly IAppNotificationService _notificationService = notificationService;
	private readonly IStringProvider _stringProvider = stringProvider;

	/// <inheritdoc />
	public void SetText(string text) {
		ArgumentNullException.ThrowIfNull(text);
		try {
			var dataPackage = new DataPackage();
			dataPackage.SetText(text);
			SetContent(dataPackage);
		} catch (Exception ex) {
			// 他のアプリがクリップボードを開いている場合などに失敗する。ログだけではコピーできたように見えるため通知する
			this._logger.LogError(ex, "クリップボードへのテキスト設定に失敗しました。");
			this.NotifyCopyFailed("Clipboard_CopyFailed_Message");
		}
	}

	/// <inheritdoc />
	public async Task SetImageAsync(string filePath) {
		ArgumentException.ThrowIfNullOrWhiteSpace(filePath);
		try {
			using var stream = await EncodeAsPngAsync(filePath);
			var dataPackage = new DataPackage();
			dataPackage.SetBitmap(RandomAccessStreamReference.CreateFromStream(stream));
			// Flush でクリップボード側へデータが書き出されるため、その後はストリームを破棄してよい
			SetContent(dataPackage);
		} catch (Exception ex) {
			// 削除済みのファイルや、Windows で読めない形式の画像も、ここで失敗として知らせる
			this._logger.LogError(ex, "クリップボードへの画像設定に失敗しました。FilePath={FilePath}", filePath);
			this.NotifyCopyFailed("Clipboard_FileCopyFailed_Message");
		}
	}

	/// <inheritdoc />
	public async Task SetFilesAsync(IReadOnlyList<string> paths) {
		ArgumentNullException.ThrowIfNull(paths);
		try {
			var items = new List<IStorageItem>(paths.Count);
			foreach (var path in paths) {
				if (await GetStorageItemAsync(path) is { } item) {
					items.Add(item);
				}
			}
			if (items.Count == 0) {
				this._logger.LogWarning("クリップボードへコピーできるファイルがありませんでした。Count={Count}", paths.Count);
				this.NotifyCopyFailed("Clipboard_FileCopyFailed_Message");
				return;
			}
			var dataPackage = new DataPackage {
				RequestedOperation = DataPackageOperation.Copy,
			};
			dataPackage.SetStorageItems(items);
			SetContent(dataPackage);
		} catch (Exception ex) {
			this._logger.LogError(ex, "クリップボードへのファイル設定に失敗しました。Count={Count}", paths.Count);
			this.NotifyCopyFailed("Clipboard_FileCopyFailed_Message");
		}
	}

	/// <summary>
	/// 内容をクリップボードに設定し、アプリを閉じても残るように確定します。
	/// </summary>
	/// <param name="dataPackage">設定する内容。</param>
	private static void SetContent(DataPackage dataPackage) {
		Clipboard.SetContent(dataPackage);
		Clipboard.Flush();
	}

	/// <summary>
	/// 画像ファイルを読み込み、EXIF の向きを反映した PNG に変換します。
	/// 貼り付け先のアプリが元の形式（HEIC など）を読めなくても貼り付けられるようにするためです。
	/// </summary>
	/// <param name="filePath">画像ファイルのフルパス。</param>
	/// <returns>PNG データを格納したストリーム。</returns>
	private static async Task<InMemoryRandomAccessStream> EncodeAsPngAsync(string filePath) {
		var file = await StorageFile.GetFileFromPathAsync(filePath);
		using var source = await file.OpenReadAsync();
		var decoder = await BitmapDecoder.CreateAsync(source);
		using var bitmap = await decoder.GetSoftwareBitmapAsync(
			BitmapPixelFormat.Bgra8,
			BitmapAlphaMode.Premultiplied,
			new BitmapTransform(),
			ExifOrientationMode.RespectExifOrientation,
			ColorManagementMode.ColorManageToSRgb);

		var output = new InMemoryRandomAccessStream();
		try {
			var encoder = await BitmapEncoder.CreateAsync(BitmapEncoder.PngEncoderId, output);
			encoder.SetSoftwareBitmap(bitmap);
			await encoder.FlushAsync();
			output.Seek(0);
			return output;
		} catch {
			output.Dispose();
			throw;
		}
	}

	/// <summary>
	/// パスに対応するファイルまたはフォルダを取得します。存在しない場合は <c>null</c> を返します。
	/// </summary>
	/// <param name="path">ファイルまたはフォルダのフルパス。</param>
	/// <returns>取得した項目。存在しない場合は <c>null</c>。</returns>
	private static async Task<IStorageItem?> GetStorageItemAsync(string path) {
		if (File.Exists(path)) {
			return await StorageFile.GetFileFromPathAsync(path);
		}
		if (Directory.Exists(path)) {
			return await StorageFolder.GetFolderFromPathAsync(path);
		}
		return null;
	}

	/// <summary>
	/// コピーに失敗したことを利用者に通知します。
	/// </summary>
	/// <param name="messageKey">通知本文の文字列リソースキー。</param>
	private void NotifyCopyFailed(string messageKey) {
		this._notificationService.Notify(AppNotification.Error(
			this._stringProvider.GetString(messageKey),
			this._stringProvider.GetString("Clipboard_CopyFailed_Title")));
	}
}