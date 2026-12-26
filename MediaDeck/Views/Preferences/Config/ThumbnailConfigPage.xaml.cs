using MediaDeck.Composition.Enum;
using MediaDeck.ViewModels.Preferences.Config;
using Microsoft.UI.Xaml;

namespace MediaDeck.Views.Preferences.Config;

/// <summary>
/// サムネイル設定ページ。
/// </summary>
public sealed partial class ThumbnailConfigPage : ThumbnailConfigPageBase {
	/// <summary>
	/// <see cref="ThumbnailConfigPage"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	public ThumbnailConfigPage() {
		this.InitializeComponent();
	}

	/// <summary>
	/// 見本の絵のうち、枠からはみ出して切り取られる部分を見せるかどうかを取得します。
	/// </summary>
	/// <param name="fitMode">サムネイルの枠への合わせ方。</param>
	/// <returns>切り取られる部分がある合わせ方の場合は <see cref="Visibility.Visible"/>。</returns>
	public static Visibility GetCroppedPartVisibility(ThumbnailFitMode fitMode) {
		return fitMode == ThumbnailFitMode.Cover ? Visibility.Visible : Visibility.Collapsed;
	}
}

/// <summary>
/// ThumbnailConfigPage の基底クラス。PageBase を介して ViewModel プロパティを提供します。
/// </summary>
public abstract class ThumbnailConfigPageBase : PageBase<ThumbnailConfigPageViewModel>;