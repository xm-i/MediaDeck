using MediaDeck.Common.Base;
using MediaDeck.Composition.Interfaces;
using MediaDeck.Composition.Interfaces.Services;
using MediaDeck.Composition.Stores.Config.Model;
using Microsoft.Extensions.Logging;

namespace MediaDeck.ViewModels.Preferences.Config;

/// <summary>
/// UI設定ページのViewModel
/// </summary>
[Inject(InjectServiceLifetime.Transient)]
public class UiConfigPageViewModel : ViewModelBase, IConfigPageViewModel {
	private readonly IMediaViewHistoryService _viewHistoryService;
	private readonly IStringProvider _stringProvider;
	private readonly ILogger<UiConfigPageViewModel> _logger;

	/// <summary>
	/// ページ名
	/// </summary>
	public string PageName {
		get;
	}

	/// <summary>
	/// ページのアイコン（Segoe Fluent Icons のグリフ文字）
	/// </summary>
	public string PageIconGlyph {
		get;
	} = "\uE737";

	/// <summary>
	/// ページの説明
	/// </summary>
	public string PageDescription {
		get;
	}

	/// <summary>
	/// タブに閉じるボタンを表示するかどうか
	/// </summary>
	public BindableReactiveProperty<bool> ShowTabCloseButton {
		get;
	}

	/// <summary>
	/// 並べ替えを結果上部のツールバーに表示するかどうか
	/// </summary>
	public BindableReactiveProperty<bool> ShowSortInToolbar {
		get;
	}

	/// <summary>
	/// グループを結果上部のツールバーに表示するかどうか
	/// </summary>
	public BindableReactiveProperty<bool> ShowGroupInToolbar {
		get;
	}

	/// <summary>
	/// フィルターを結果上部のツールバーに表示するかどうか
	/// </summary>
	public BindableReactiveProperty<bool> ShowFilterInToolbar {
		get;
	}

	/// <summary>
	/// 内蔵プレイヤーで、前回やめた位置の続きから動画を再生するかどうか
	/// </summary>
	public BindableReactiveProperty<bool> ResumeVideoPlayback {
		get;
	}

	/// <summary>
	/// グリッドで動画のカードにマウスカーソルを載せたとき、音なしのプレビューを再生するかどうか
	/// </summary>
	public BindableReactiveProperty<bool> VideoHoverPreview {
		get;
	}

	/// <summary>
	/// 詳細ビューアと全画面表示で、数字キーで評価を付けたら次のファイルへ進むかどうか
	/// </summary>
	public BindableReactiveProperty<bool> AdvanceAfterRating {
		get;
	}

	/// <summary>
	/// ファイルを開いた履歴を記録するかどうか
	/// </summary>
	public BindableReactiveProperty<bool> RecordViewHistory {
		get;
	}

	/// <summary>
	/// 閲覧履歴を消去している途中かどうか
	/// </summary>
	public BindableReactiveProperty<bool> IsClearingViewHistory {
		get;
	}

	/// <summary>
	/// 閲覧履歴を消去できたことを伝えるメッセージ。伝えることがない場合は空
	/// </summary>
	public BindableReactiveProperty<string> ViewHistorySuccessMessage {
		get;
	}

	/// <summary>
	/// 閲覧履歴を消去できなかったことを伝えるメッセージ。伝えることがない場合は空
	/// </summary>
	public BindableReactiveProperty<string> ViewHistoryErrorMessage {
		get;
	}

	/// <summary>
	/// <see cref="UiConfigPageViewModel"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="uiConfig">UI設定モデル</param>
	/// <param name="viewHistoryService">ファイルを開いた履歴を記録するサービス</param>
	/// <param name="stringProvider">文字列プロバイダー</param>
	/// <param name="logger">ロガー</param>
	public UiConfigPageViewModel(
		UiConfigModel uiConfig,
		IMediaViewHistoryService viewHistoryService,
		IStringProvider stringProvider,
		ILogger<UiConfigPageViewModel> logger) {
		this._viewHistoryService = viewHistoryService;
		this._stringProvider = stringProvider;
		this._logger = logger;
		this.PageName = stringProvider.GetString("Config_Ui_Name");
		this.PageDescription = stringProvider.GetString("Config_Ui_Description");

		this.ShowTabCloseButton = new BindableReactiveProperty<bool>(uiConfig.ShowTabCloseButton.Value)
			.AddTo(this.CompositeDisposable);

		this.ShowTabCloseButton
			.Subscribe(value => uiConfig.ShowTabCloseButton.Value = value)
			.AddTo(this.CompositeDisposable);

		this.ShowSortInToolbar = new BindableReactiveProperty<bool>(uiConfig.ShowSortInToolbar.Value)
			.AddTo(this.CompositeDisposable);
		this.ShowSortInToolbar
			.Subscribe(value => uiConfig.ShowSortInToolbar.Value = value)
			.AddTo(this.CompositeDisposable);
		this.ShowGroupInToolbar = new BindableReactiveProperty<bool>(uiConfig.ShowGroupInToolbar.Value)
			.AddTo(this.CompositeDisposable);
		this.ShowGroupInToolbar
			.Subscribe(value => uiConfig.ShowGroupInToolbar.Value = value)
			.AddTo(this.CompositeDisposable);
		this.ShowFilterInToolbar = new BindableReactiveProperty<bool>(uiConfig.ShowFilterInToolbar.Value)
			.AddTo(this.CompositeDisposable);
		this.ShowFilterInToolbar
			.Subscribe(value => uiConfig.ShowFilterInToolbar.Value = value)
			.AddTo(this.CompositeDisposable);
		this.ResumeVideoPlayback = new BindableReactiveProperty<bool>(uiConfig.ResumeVideoPlayback.Value)
			.AddTo(this.CompositeDisposable);
		this.ResumeVideoPlayback
			.Subscribe(value => uiConfig.ResumeVideoPlayback.Value = value)
			.AddTo(this.CompositeDisposable);
		this.VideoHoverPreview = new BindableReactiveProperty<bool>(uiConfig.VideoHoverPreview.Value)
			.AddTo(this.CompositeDisposable);
		this.VideoHoverPreview
			.Subscribe(value => uiConfig.VideoHoverPreview.Value = value)
			.AddTo(this.CompositeDisposable);
		this.AdvanceAfterRating = new BindableReactiveProperty<bool>(uiConfig.AdvanceAfterRating.Value)
			.AddTo(this.CompositeDisposable);
		this.AdvanceAfterRating
			.Subscribe(value => uiConfig.AdvanceAfterRating.Value = value)
			.AddTo(this.CompositeDisposable);
		this.RecordViewHistory = new BindableReactiveProperty<bool>(uiConfig.RecordViewHistory.Value)
			.AddTo(this.CompositeDisposable);
		this.RecordViewHistory
			.Subscribe(value => uiConfig.RecordViewHistory.Value = value)
			.AddTo(this.CompositeDisposable);
		this.IsClearingViewHistory = new BindableReactiveProperty<bool>(false).AddTo(this.CompositeDisposable);
		this.ViewHistorySuccessMessage = new BindableReactiveProperty<string>(string.Empty).AddTo(this.CompositeDisposable);
		this.ViewHistoryErrorMessage = new BindableReactiveProperty<string>(string.Empty).AddTo(this.CompositeDisposable);
	}

	/// <summary>
	/// 閲覧履歴をすべて消去し、結果をメッセージで伝えます。
	/// </summary>
	/// <returns>消去が終わると完了するタスク</returns>
	public async Task ClearViewHistoryAsync() {
		if (this.IsClearingViewHistory.Value) {
			return;
		}
		this.IsClearingViewHistory.Value = true;
		this.ViewHistorySuccessMessage.Value = string.Empty;
		this.ViewHistoryErrorMessage.Value = string.Empty;
		var isCleared = await this.TryClearViewHistoryAsync();
		// 消去している間に設定画面が閉じられることがある
		if (this.DisposeState != DisposeState.NotDisposed) {
			return;
		}
		if (isCleared) {
			this.ViewHistorySuccessMessage.Value = this._stringProvider.GetString("UiConfigPage_ViewHistoryCleared");
		} else {
			this.ViewHistoryErrorMessage.Value = this._stringProvider.GetString("UiConfigPage_ViewHistoryClearError");
		}
		this.IsClearingViewHistory.Value = false;
	}

	/// <summary>
	/// 閲覧履歴をすべて消去します。
	/// </summary>
	/// <returns>消去できた場合は true</returns>
	private async Task<bool> TryClearViewHistoryAsync() {
		try {
			await this._viewHistoryService.ClearAsync();
			return true;
		} catch (Exception ex) {
			this._logger.LogError(ex, "閲覧履歴の消去に失敗しました。");
			return false;
		}
	}
}