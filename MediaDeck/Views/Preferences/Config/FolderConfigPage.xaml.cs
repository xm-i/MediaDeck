using MediaDeck.ViewModels.Preferences.Config;

namespace MediaDeck.Views.Preferences.Config;

/// <summary>
/// フォルダ設定ページ。
/// </summary>
public sealed partial class FolderConfigPage : FolderConfigPageBase {
	/// <summary>
	/// <see cref="FolderConfigPage"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	public FolderConfigPage() {
		this.InitializeComponent();
	}
}

/// <summary>
/// FolderConfigPage の基底クラス。PageBase を介して ViewModel プロパティを提供します。
/// </summary>
public abstract class FolderConfigPageBase : PageBase<FolderConfigPageViewModel>;