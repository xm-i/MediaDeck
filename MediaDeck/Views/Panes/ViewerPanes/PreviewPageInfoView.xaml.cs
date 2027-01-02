using MediaDeck.ViewModels.Panes.ViewerPanes;
using Microsoft.UI.Xaml.Input;

namespace MediaDeck.Views.Panes.ViewerPanes;

/// <summary>
/// ビューアの右に出す、表示中のページ（アーカイブ内のファイル）の情報。
/// </summary>
public sealed partial class PreviewPageInfoView {
	/// <summary>
	/// <see cref="PreviewPageInfoView"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	public PreviewPageInfoView() {
		this.InitializeComponent();
	}

	/// <summary>
	/// 端までスクロールしたあとのホイールを、ここで止めます。止めないと、内部ビューアが前後のファイルへ移ってしまいます。
	/// </summary>
	/// <param name="sender">イベント発生元。</param>
	/// <param name="e">イベント引数。</param>
	private void Root_PointerWheelChanged(object sender, PointerRoutedEventArgs e) {
		e.Handled = true;
	}
}

/// <summary>
/// <see cref="PreviewPageInfoView"/> の基底クラス。UserControlBase を介して ViewModel プロパティを提供します。
/// </summary>
public abstract class PreviewPageInfoViewUserControl : UserControlBase<PreviewPageInfoViewModel>;