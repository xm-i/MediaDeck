using System.Windows.Input;
using MediaDeck.ViewModels.Panes.DetailPanes;
using Microsoft.UI.Xaml;

namespace MediaDeck.Views.Panes.DetailPanes;

/// <summary>
/// 詳細情報ペインのセレクター。
/// </summary>
public sealed partial class DetailSelector {
	/// <summary>
	/// ペインを隠すコマンドの依存関係プロパティ。
	/// </summary>
	public static readonly DependencyProperty HidePaneCommandProperty =
		DependencyProperty.Register(
			nameof(HidePaneCommand),
			typeof(ICommand),
			typeof(DetailSelector),
			new PropertyMetadata(null));

	/// <summary>
	/// 見出しの「隠す」ボタンで実行するコマンドを取得または設定します。
	/// </summary>
	public ICommand? HidePaneCommand {
		get {
			return (ICommand?)this.GetValue(HidePaneCommandProperty);
		}

		set {
			this.SetValue(HidePaneCommandProperty, value);
		}
	}

	/// <summary>
	/// <see cref="DetailSelector"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	public DetailSelector() {
		this.InitializeComponent();
		this.PropertiesPaneRow.MinHeight = DetailSelectorViewModel.PropertiesPaneMinHeight;
		this.TagsPaneRow.MinHeight = DetailSelectorViewModel.TagsPaneMinHeight;
	}

	/// <summary>
	/// 表示領域の高さが変わったときに、上段のプロパティ領域が最小の高さを下回らないよう、下段のタグ領域の最大の高さを制限します。
	/// </summary>
	/// <param name="sender">イベント発生元。</param>
	/// <param name="e">イベント引数。</param>
	private void DetailContentGrid_SizeChanged(object sender, SizeChangedEventArgs e) {
		this.TagsPaneRow.MaxHeight = DetailSelectorViewModel.CalculateTagsPaneMaxHeight(
			this.DetailContentGrid.ActualHeight,
			this.TagsPaneSplitter.ActualHeight);
	}
}

/// <summary>
/// DetailSelector の基底クラス。UserControlBase を介して ViewModel プロパティを提供します。
/// </summary>
public abstract class DetailSelectorUserControl : UserControlBase<DetailSelectorViewModel>;