using MediaDeck.ViewModels.Panes.DetailPanes;

namespace MediaDeck.Views.Panes.DetailPanes;

/// <summary>
/// プロパティおよびメタデータ詳細表示を行うビュー。
/// </summary>
public sealed partial class PropertiesDetail {
	/// <summary>
	/// 評価が同じとみなす差の上限。多数のファイルの平均と整数の評価を取り違えないよう、小さい値にする。
	/// </summary>
	private const double RateTolerance = 1e-9;

	/// <summary>
	/// <see cref="PropertiesDetail"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	public PropertiesDetail() {
		this.InitializeComponent();
	}

	/// <summary>
	/// 評価コントロールが操作されたときに、選択中のファイルの評価を変更します。
	/// </summary>
	private void RatingControl_ValueChanged(Microsoft.UI.Xaml.Controls.RatingControl sender, object args) {
		if (this.ViewModel is not { } vm) {
			return;
		}

		// 選択の切り替えで表示が変わっただけのときは保存しない
		if (Math.Abs(sender.Value - vm.Rate.Value) <= RateTolerance) {
			return;
		}

		var rate = vm.ResolveInputRate(sender.Value);
		if (Math.Abs(rate - sender.Value) > RateTolerance) {
			// コントロールは評価なしに戻っているため、保存する評価に表示を合わせる
			sender.Value = rate;
		}
		vm.UpdateRateCommand.Execute(rate);
	}

	/// <summary>
	/// 説明文の入力欄からフォーカスが外れたとき（または入力欄が破棄されるとき）に、内容を自動で保存します。
	/// </summary>
	private void DescriptionTextBox_LostFocus(object sender, Microsoft.UI.Xaml.RoutedEventArgs e) {
		// この時点で入力欄の表示が別のファイルに切り替わっていることがあるため、入力欄からは読まない
		this.ViewModel?.CommitDescriptionEdit();
	}

	/// <inheritdoc />
	protected override void OnViewModelChanged(PropertiesDetailViewModel? oldViewModel, PropertiesDetailViewModel? newViewModel) {
		base.OnViewModelChanged(oldViewModel, newViewModel);
		// 入力したまま別のタブへ切り替わった場合は、切り替わる前のタブのファイルに保存する
		oldViewModel?.CommitDescriptionEdit();
	}
}

/// <summary>
/// PropertiesDetail の基底クラス。UserControlBase を介して ViewModel プロパティを提供します。
/// </summary>
public abstract class PropertiesDetailUserControl : UserControlBase<PropertiesDetailViewModel>;