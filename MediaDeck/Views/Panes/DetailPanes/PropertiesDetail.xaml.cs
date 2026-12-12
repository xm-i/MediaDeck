using MediaDeck.ViewModels.Panes.DetailPanes;

namespace MediaDeck.Views.Panes.DetailPanes;

/// <summary>
/// プロパティおよびメタデータ詳細表示を行うビュー。
/// </summary>
public sealed partial class PropertiesDetail {
	/// <summary>
	/// <see cref="PropertiesDetail"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	public PropertiesDetail() {
		this.InitializeComponent();
	}

	private void RatingControl_ValueChanged(Microsoft.UI.Xaml.Controls.RatingControl sender, object args) {
		if (this.ViewModel is not { } vm) {
			return;
		}

		vm.UpdateRateCommand.Execute(sender.Value);
	}

	/// <summary>
	/// 説明文の入力欄にフォーカスが入ったときに、編集の開始を記録します。
	/// </summary>
	private void DescriptionTextBox_GotFocus(object sender, Microsoft.UI.Xaml.RoutedEventArgs e) {
		this.ViewModel?.BeginDescriptionEdit();
	}

	/// <summary>
	/// 説明文の入力欄からフォーカスが外れたとき（または入力欄が破棄されるとき）に、内容を自動で保存します。
	/// </summary>
	private void DescriptionTextBox_LostFocus(object sender, Microsoft.UI.Xaml.RoutedEventArgs e) {
		if (sender is Microsoft.UI.Xaml.Controls.TextBox textBox) {
			this.ViewModel?.CommitDescriptionEdit(textBox.Text);
		}
	}
}

/// <summary>
/// PropertiesDetail の基底クラス。UserControlBase を介して ViewModel プロパティを提供します。
/// </summary>
public abstract class PropertiesDetailUserControl : UserControlBase<PropertiesDetailViewModel>;