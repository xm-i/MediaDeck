using MediaDeck.ViewModels.Preferences.Config;

namespace MediaDeck.Views.Preferences.Config;

/// <summary>
/// UI設定ページ。
/// </summary>
public sealed partial class UiConfigPage : UiConfigPageBase {
	/// <summary>
	/// <see cref="UiConfigPage"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	public UiConfigPage() {
		this.InitializeComponent();
	}
}

/// <summary>
/// UiConfigPage の基底クラス。PageBase を介して ViewModel プロパティを提供します。
/// </summary>
public abstract class UiConfigPageBase : PageBase<UiConfigPageViewModel>;