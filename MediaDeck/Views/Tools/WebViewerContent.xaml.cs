using MediaDeck.ViewModels.Tools;
using Microsoft.UI.Xaml.Controls;

namespace MediaDeck.Views.Tools;

/// <summary>
/// LAN 内 Web ビューアのサーバーの操作と設定のビュー。
/// </summary>
public sealed partial class WebViewerContent : WebViewerContentUserControl {
	/// <summary>
	/// <see cref="WebViewerContent"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	public WebViewerContent() {
		this.InitializeComponent();
	}

	/// <summary>
	/// 真偽値を反転します（x:Bind の関数バインディング用）。
	/// </summary>
	/// <param name="value">真偽値</param>
	/// <returns>反転した値</returns>
	public static bool Not(bool value) {
		return !value;
	}

	/// <summary>
	/// 文字列が空でないかどうかを判定します（x:Bind の関数バインディング用）。
	/// </summary>
	/// <param name="value">文字列</param>
	/// <returns>空でない場合は true</returns>
	public static bool HasText(string? value) {
		return !string.IsNullOrEmpty(value);
	}

	/// <summary>
	/// 証明書の作成・読み込みの結果の表示の重要度を取得します（x:Bind の関数バインディング用）。
	/// </summary>
	/// <param name="isError">失敗を表すかどうか</param>
	/// <returns>表示の重要度</returns>
	public static InfoBarSeverity ToCertificateMessageSeverity(bool isError) {
		return isError ? InfoBarSeverity.Error : InfoBarSeverity.Success;
	}
}

/// <summary>
/// WebViewerContent の基底クラス。UserControlBase を介して ViewModel プロパティを提供します。
/// </summary>
public abstract class WebViewerContentUserControl : UserControlBase<WebViewerWindowViewModel>;