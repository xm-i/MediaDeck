using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace MediaDeck.Views.Controls;

/// <summary>
/// すべてのアイテムが表示範囲にちょうど収まるよう、アイテムの大きさを列数と行数から決める <see cref="GridView"/>。
/// パネルには <see cref="ItemsWrapGrid"/> を使い、アイテムは <see cref="ItemsControl.ItemsSource"/> をまとめて差し替えて変えます。
/// </summary>
public sealed partial class FillGridView : GridView {
	/// <summary>
	/// 列数の依存関係プロパティ。
	/// </summary>
	public static readonly DependencyProperty ColumnsProperty =
		DependencyProperty.Register(
			nameof(Columns),
			typeof(int),
			typeof(FillGridView),
			new PropertyMetadata(1, (d, _) => ((FillGridView)d).UpdateItemSize()));

	/// <summary>
	/// 列の最小の幅の依存関係プロパティ。
	/// </summary>
	public static readonly DependencyProperty MinColumnWidthProperty =
		DependencyProperty.Register(
			nameof(MinColumnWidth),
			typeof(double),
			typeof(FillGridView),
			new PropertyMetadata(0d, (d, _) => ((FillGridView)d).UpdateItemSize()));

	/// <summary>
	/// 行の最小の高さの依存関係プロパティ。
	/// </summary>
	public static readonly DependencyProperty MinRowHeightProperty =
		DependencyProperty.Register(
			nameof(MinRowHeight),
			typeof(double),
			typeof(FillGridView),
			new PropertyMetadata(1d, (d, _) => ((FillGridView)d).UpdateItemSize()));

	/// <summary>
	/// <see cref="FillGridView"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	public FillGridView() {
		this.SizeChanged += (_, _) => this.UpdateItemSize();
		this.RegisterPropertyChangedCallback(ItemsSourceProperty, (_, _) => this.UpdateItemSizeAfterLayout());
	}

	/// <summary>
	/// 列数。<see cref="MinColumnWidth"/> を確保できない場合は、これより少なくします。
	/// </summary>
	public int Columns {
		get {
			return (int)this.GetValue(ColumnsProperty);
		}
		set {
			this.SetValue(ColumnsProperty, value);
		}
	}

	/// <summary>
	/// 列の最小の幅 (px)。0 の場合は、狭くても列数を変えません。
	/// </summary>
	public double MinColumnWidth {
		get {
			return (double)this.GetValue(MinColumnWidthProperty);
		}
		set {
			this.SetValue(MinColumnWidthProperty, value);
		}
	}

	/// <summary>
	/// 行の最小の高さ (px)。すべての行が収まらない場合は、縦にスクロールします。
	/// </summary>
	public double MinRowHeight {
		get {
			return (double)this.GetValue(MinRowHeightProperty);
		}
		set {
			this.SetValue(MinRowHeightProperty, value);
		}
	}

	/// <summary>
	/// 次のレイアウトの後で、アイテムの大きさを更新します。
	/// パネルは最初のアイテムを並べるときに作られるため、アイテムを差し替えた時点ではまだないことがあります。
	/// </summary>
	private void UpdateItemSizeAfterLayout() {
		this.LayoutUpdated -= this.OnLayoutUpdated;
		this.LayoutUpdated += this.OnLayoutUpdated;
	}

	/// <summary>
	/// レイアウトの後で、アイテムの大きさを 1 回だけ更新します。隠れているときは、表示されたときの大きさの変更で更新します。
	/// </summary>
	/// <param name="sender">イベント発生元。</param>
	/// <param name="e">イベント引数。</param>
	private void OnLayoutUpdated(object? sender, object e) {
		this.LayoutUpdated -= this.OnLayoutUpdated;
		this.UpdateItemSize();
	}

	/// <summary>
	/// 表示範囲の大きさとアイテムの数に合わせて、アイテムの大きさを更新します。
	/// </summary>
	private void UpdateItemSize() {
		if (this.ItemsPanelRoot is not ItemsWrapGrid panel || this.Items.Count == 0 || this.ActualWidth <= 0 || this.ActualHeight <= 0) {
			return;
		}
		var columns = this.MinColumnWidth > 0
			? Math.Clamp((int)(this.ActualWidth / this.MinColumnWidth), 1, this.Columns)
			: this.Columns;
		var rows = (this.Items.Count + columns - 1) / columns;
		panel.MaximumRowsOrColumns = columns;
		panel.ItemWidth = Math.Max(1, Math.Floor(this.ActualWidth / columns));
		panel.ItemHeight = Math.Max(this.MinRowHeight, Math.Floor(this.ActualHeight / rows));
	}
}