using MediaDeck.Common.Base;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces;
using MediaDeck.Composition.Stores.Config.Model;
using MediaDeck.Composition.Stores.State.Model;
using MediaDeck.Core.Primitives;

namespace MediaDeck.ViewModels.Preferences.Config;

/// <summary>
/// UI設定ページのViewModel
/// </summary>
[Inject(InjectServiceLifetime.Transient)]
public class UiConfigPageViewModel : ViewModelBase, IConfigPageViewModel {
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
	/// 並べ替えのボタンを検索バーに表示するかどうか
	/// </summary>
	public BindableReactiveProperty<bool> ShowSortInSearchBar {
		get;
	}

	/// <summary>
	/// グループのボタンを検索バーに表示するかどうか
	/// </summary>
	public BindableReactiveProperty<bool> ShowGroupInSearchBar {
		get;
	}

	/// <summary>
	/// フィルターのボタンを検索バーに表示するかどうか
	/// </summary>
	public BindableReactiveProperty<bool> ShowFilterInSearchBar {
		get;
	}

	/// <summary>
	/// ビューごとの、切り替えボタンに出すかどうかの設定
	/// </summary>
	public IReadOnlyList<ViewerVisibilityViewModel> ViewerVisibilities {
		get;
	}

	/// <summary>
	/// 地図タイルの種類の選択肢
	/// </summary>
	public IReadOnlyList<DisplayObject<MapStyle>> MapStyleOptions {
		get;
	}

	/// <summary>
	/// 選択中の地図タイルの種類
	/// </summary>
	public BindableReactiveProperty<DisplayObject<MapStyle>?> SelectedMapStyle {
		get;
	}

	/// <summary>
	/// 内蔵プレイヤーで、前回やめた位置の続きから動画を再生するかどうか
	/// </summary>
	public BindableReactiveProperty<bool> ResumeVideoPlayback {
		get;
	}

	/// <summary>
	/// 動画の再生が終わったあとの動きの選択肢
	/// </summary>
	public IReadOnlyList<DisplayObject<VideoEndAction>> VideoEndActionOptions {
		get;
	}

	/// <summary>
	/// 選択中の、動画の再生が終わったあとの動き
	/// </summary>
	public BindableReactiveProperty<DisplayObject<VideoEndAction>?> SelectedVideoEndAction {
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
	/// <see cref="UiConfigPageViewModel"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="uiConfig">UI設定モデル</param>
	/// <param name="stringProvider">文字列プロバイダー</param>
	public UiConfigPageViewModel(
		UiConfigModel uiConfig,
		IStringProvider stringProvider) {
		this.PageName = stringProvider.GetString("Config_Ui_Name");
		this.PageDescription = stringProvider.GetString("Config_Ui_Description");

		this.ShowTabCloseButton = new BindableReactiveProperty<bool>(uiConfig.ShowTabCloseButton.Value)
			.AddTo(this.CompositeDisposable);

		this.ShowTabCloseButton
			.Subscribe(value => uiConfig.ShowTabCloseButton.Value = value)
			.AddTo(this.CompositeDisposable);

		this.ShowSortInSearchBar = new BindableReactiveProperty<bool>(uiConfig.ShowSortInSearchBar.Value)
			.AddTo(this.CompositeDisposable);
		this.ShowSortInSearchBar
			.Subscribe(value => uiConfig.ShowSortInSearchBar.Value = value)
			.AddTo(this.CompositeDisposable);
		this.ShowGroupInSearchBar = new BindableReactiveProperty<bool>(uiConfig.ShowGroupInSearchBar.Value)
			.AddTo(this.CompositeDisposable);
		this.ShowGroupInSearchBar
			.Subscribe(value => uiConfig.ShowGroupInSearchBar.Value = value)
			.AddTo(this.CompositeDisposable);
		this.ShowFilterInSearchBar = new BindableReactiveProperty<bool>(uiConfig.ShowFilterInSearchBar.Value)
			.AddTo(this.CompositeDisposable);
		this.ShowFilterInSearchBar
			.Subscribe(value => uiConfig.ShowFilterInSearchBar.Value = value)
			.AddTo(this.CompositeDisposable);
		this.ViewerVisibilities = Enum.GetValues<ViewerType>()
			.Select(x => new ViewerVisibilityViewModel(x, uiConfig, stringProvider).AddTo(this.CompositeDisposable))
			.ToArray();
		this.MapStyleOptions = Enum.GetValues<MapStyle>()
			.Select(x => new DisplayObject<MapStyle>(stringProvider.GetString($"Config_Ui_MapStyle_{x}"), x))
			.ToArray();
		this.SelectedMapStyle = new BindableReactiveProperty<DisplayObject<MapStyle>?>(
				this.MapStyleOptions.FirstOrDefault(x => x.Value == uiConfig.MapStyle.Value) ?? this.MapStyleOptions[0])
			.AddTo(this.CompositeDisposable);
		// 画面側の選択が外れて null が届いても、設定は変えない
		this.SelectedMapStyle
			.Subscribe(option => uiConfig.MapStyle.Value = option?.Value ?? uiConfig.MapStyle.Value)
			.AddTo(this.CompositeDisposable);
		this.ResumeVideoPlayback = new BindableReactiveProperty<bool>(uiConfig.ResumeVideoPlayback.Value)
			.AddTo(this.CompositeDisposable);
		this.ResumeVideoPlayback
			.Subscribe(value => uiConfig.ResumeVideoPlayback.Value = value)
			.AddTo(this.CompositeDisposable);
		this.VideoEndActionOptions = Enum.GetValues<VideoEndAction>()
			.Select(x => new DisplayObject<VideoEndAction>(stringProvider.GetString($"Config_Ui_VideoEndAction_{x}"), x))
			.ToArray();
		this.SelectedVideoEndAction = new BindableReactiveProperty<DisplayObject<VideoEndAction>?>(
				this.VideoEndActionOptions.FirstOrDefault(x => x.Value == uiConfig.VideoEndAction.Value) ?? this.VideoEndActionOptions[0])
			.AddTo(this.CompositeDisposable);
		// 画面側の選択が外れて null が届いても、設定は変えない
		this.SelectedVideoEndAction
			.Subscribe(option => uiConfig.VideoEndAction.Value = option?.Value ?? uiConfig.VideoEndAction.Value)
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
	}
}