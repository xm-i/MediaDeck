using MediaDeck.Common.Base;
using MediaDeck.Common.Extensions;
using MediaDeck.Composition.Interfaces;
using MediaDeck.Composition.Stores.Config.Model;
using MediaDeck.Composition.Stores.State.Model;
using MediaDeck.ViewModels.Panes.ViewerPanes;

namespace MediaDeck.ViewModels.Preferences.Config;

/// <summary>
/// ビュー 1 つ分の、切り替えボタンに出すかどうかの設定の ViewModel。
/// </summary>
public class ViewerVisibilityViewModel : ViewModelBase {
	/// <summary>
	/// <see cref="ViewerVisibilityViewModel"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="viewerType">ビューの種類。</param>
	/// <param name="uiConfig">UI 設定モデル。</param>
	/// <param name="stringProvider">文字列プロバイダー。</param>
	public ViewerVisibilityViewModel(ViewerType viewerType, UiConfigModel uiConfig, IStringProvider stringProvider) {
		this.Name = stringProvider.GetString($"ViewerType_{viewerType}");
		this.IconGlyph = ViewerTypeIcon.GetGlyph(viewerType);
		var visibility = uiConfig.GetViewerVisibility(viewerType);
		this.IsVisible = visibility.ToTwoWayBindableReactiveProperty(visibility.Value, this.CompositeDisposable);
		this.CanChange = CreateCanChange(viewerType, uiConfig)
			.ToBindableReactiveProperty(true)
			.AddTo(this.CompositeDisposable);
	}

	/// <summary>
	/// ビューの名前を取得します。
	/// </summary>
	public string Name {
		get;
	}

	/// <summary>
	/// アイコン（Segoe Fluent Icons のグリフ文字）を取得します。
	/// </summary>
	public string IconGlyph {
		get;
	}

	/// <summary>
	/// 切り替えボタンに出すかどうかを取得します。
	/// </summary>
	public BindableReactiveProperty<bool> IsVisible {
		get;
	}

	/// <summary>
	/// 設定を変えられるかどうかを取得します。
	/// </summary>
	public BindableReactiveProperty<bool> CanChange {
		get;
	}

	/// <summary>
	/// 設定を変えられるかどうかの通知を作ります。グリッドとリストは、もう一方を隠している間は隠せません。
	/// </summary>
	/// <param name="viewerType">ビューの種類。</param>
	/// <param name="uiConfig">UI 設定モデル。</param>
	/// <returns>設定を変えられるかどうかの通知。</returns>
	private static Observable<bool> CreateCanChange(ViewerType viewerType, UiConfigModel uiConfig) {
		return viewerType switch {
			ViewerType.Wrap => uiConfig.ShowWrapViewer.CombineLatest(uiConfig.ShowListViewer, CanChangeWith),
			ViewerType.List => uiConfig.ShowListViewer.CombineLatest(uiConfig.ShowWrapViewer, CanChangeWith),
			_ => Observable.Return(true)
		};

		static bool CanChangeWith(bool isVisible, bool isOtherVisible) {
			return !isVisible || isOtherVisible;
		}
	}
}
