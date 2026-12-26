using MediaDeck.Common.Base;
using MediaDeck.Composition.Interfaces;
using MediaDeck.Composition.Interfaces.Services;
using MediaDeck.Composition.Objects;
using Microsoft.Extensions.Logging;

namespace MediaDeck.ViewModels.Tools;

/// <summary>
/// メンテナンス画面の、閲覧履歴の消去の ViewModel。
/// </summary>
[Inject(InjectServiceLifetime.Transient)]
public class ViewHistoryMaintenanceViewModel : ViewModelBase {
	private readonly IMediaViewHistoryService _viewHistoryService;
	private readonly IAppNotificationService _notificationService;
	private readonly IStringProvider _stringProvider;
	private readonly ILogger<ViewHistoryMaintenanceViewModel> _logger;

	/// <summary>
	/// <see cref="ViewHistoryMaintenanceViewModel"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="viewHistoryService">ファイルを開いた履歴を記録するサービス。</param>
	/// <param name="notificationService">画面を閉じたあとに結果を伝えるための通知サービス。</param>
	/// <param name="stringProvider">文字列リソース。</param>
	/// <param name="logger">ロガー。</param>
	public ViewHistoryMaintenanceViewModel(
		IMediaViewHistoryService viewHistoryService,
		IAppNotificationService notificationService,
		IStringProvider stringProvider,
		ILogger<ViewHistoryMaintenanceViewModel> logger) {
		this._viewHistoryService = viewHistoryService;
		this._notificationService = notificationService;
		this._stringProvider = stringProvider;
		this._logger = logger;
		this.IsBusy = new BindableReactiveProperty<bool>(false).AddTo(this.CompositeDisposable);
		this.SuccessMessage = new BindableReactiveProperty<string>(string.Empty).AddTo(this.CompositeDisposable);
		this.ErrorMessage = new BindableReactiveProperty<string>(string.Empty).AddTo(this.CompositeDisposable);
	}

	/// <summary>
	/// 消去している途中かどうかを取得します。
	/// </summary>
	public BindableReactiveProperty<bool> IsBusy {
		get;
	}

	/// <summary>
	/// 消去できたことを伝えるメッセージを取得します。伝えることが無い場合は空です。
	/// </summary>
	public BindableReactiveProperty<string> SuccessMessage {
		get;
	}

	/// <summary>
	/// 消去できなかったことを伝えるメッセージを取得します。エラーが無い場合は空です。
	/// </summary>
	public BindableReactiveProperty<string> ErrorMessage {
		get;
	}

	/// <summary>
	/// 閲覧履歴をすべて消去し、結果をメッセージで伝えます。
	/// 消去中に画面が閉じられた場合も消去は続け、結果は通知で伝えます。
	/// </summary>
	/// <returns>消去が終わると完了するタスク。</returns>
	public async Task ClearAsync() {
		if (this.IsBusy.Value) {
			return;
		}
		this.IsBusy.Value = true;
		this.SuccessMessage.Value = string.Empty;
		this.ErrorMessage.Value = string.Empty;
		var isCleared = await this.TryClearAsync();

		var message = this._stringProvider.GetString(isCleared ? "Maintenance_ViewHistoryCleared" : "Maintenance_ViewHistoryClearError");
		if (this.DisposeState != DisposeState.NotDisposed) {
			this._notificationService.Notify(isCleared ? AppNotification.Success(message) : AppNotification.Error(message));
			return;
		}
		(isCleared ? this.SuccessMessage : this.ErrorMessage).Value = message;
		this.IsBusy.Value = false;
	}

	/// <summary>
	/// 閲覧履歴をすべて消去します。
	/// </summary>
	/// <returns>消去できた場合は <c>true</c>。</returns>
	private async Task<bool> TryClearAsync() {
		try {
			await this._viewHistoryService.ClearAsync();
			return true;
		} catch (Exception ex) {
			this._logger.LogError(ex, "閲覧履歴の消去に失敗しました。");
			return false;
		}
	}
}