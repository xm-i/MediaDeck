using MediaDeck.Common.Base;
using MediaDeck.Composition.Interfaces;
using MediaDeck.Composition.Interfaces.Services;
using MediaDeck.Composition.Objects;
using Microsoft.Extensions.Logging;
using Windows.ApplicationModel.DataTransfer;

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
			Clipboard.SetContent(dataPackage);
			Clipboard.Flush();
		} catch (Exception ex) {
			// 他のアプリがクリップボードを開いている場合などに失敗する。ログだけではコピーできたように見えるため通知する
			this._logger.LogError(ex, "クリップボードへのテキスト設定に失敗しました。");
			this._notificationService.Notify(AppNotification.Error(
				this._stringProvider.GetString("Clipboard_CopyFailed_Message"),
				this._stringProvider.GetString("Clipboard_CopyFailed_Title")));
		}
	}
}