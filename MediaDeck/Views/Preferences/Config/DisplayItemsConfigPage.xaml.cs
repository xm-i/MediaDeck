using MediaDeck.ViewModels.Preferences.Config;

namespace MediaDeck.Views.Preferences.Config;

/// <summary>
/// 詳細ペインとグリッドのカードに表示する項目の設定ページ。
/// </summary>
public sealed partial class DisplayItemsConfigPage : DisplayItemsConfigPageBase {
	/// <summary>
	/// <see cref="DisplayItemsConfigPage"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	public DisplayItemsConfigPage() {
		this.InitializeComponent();
	}
}

/// <summary>
/// DisplayItemsConfigPage の基底クラス。PageBase を介して ViewModel プロパティを提供します。
/// </summary>
public abstract class DisplayItemsConfigPageBase : PageBase<DisplayItemsConfigPageViewModel>;