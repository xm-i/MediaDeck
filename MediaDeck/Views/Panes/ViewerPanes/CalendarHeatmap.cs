using System.Collections.Generic;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.Foundation;

namespace MediaDeck.Views.Panes.ViewerPanes;

/// <summary>
/// カレンダーの年表示で、1 か月分の日ごとの件数を色の濃さで表すパネル。
/// </summary>
public sealed partial class CalendarHeatmap : Panel {
	private const int Columns = 7;

	/// <summary>1 か月が最も多くの週にまたがるときの行数。どの月もマスの大きさを揃えるため、少ない月でも空ける</summary>
	private const int Rows = 6;

	/// <summary>マスの間隔 (px)</summary>
	private const double Spacing = 2;

	/// <summary>
	/// 日ごとの件数の段階の依存関係プロパティ。
	/// </summary>
	public static readonly DependencyProperty LevelsProperty =
		DependencyProperty.Register(
			nameof(Levels),
			typeof(IReadOnlyList<int?>),
			typeof(CalendarHeatmap),
			new PropertyMetadata(null, (d, _) => ((CalendarHeatmap)d).UpdateCells()));

	/// <summary>
	/// 週の始まりから並べた、日ごとの件数の段階（0～4）。月の外のマスは <c>null</c>。
	/// </summary>
	public IReadOnlyList<int?>? Levels {
		get {
			return (IReadOnlyList<int?>?)this.GetValue(LevelsProperty);
		}
		set {
			this.SetValue(LevelsProperty, value);
		}
	}

	/// <summary>
	/// 段階に応じたマスのスタイルを返します。
	/// </summary>
	/// <param name="level">件数の段階。</param>
	/// <returns>マスのスタイル。</returns>
	public static Style? GetCellStyle(int level) {
		return Application.Current.Resources[level > 0 ? "CalendarHeatCellStyle" : "CalendarHeatEmptyCellStyle"] as Style;
	}

	/// <summary>
	/// 段階に応じたマスの不透明度を返します。
	/// </summary>
	/// <param name="level">件数の段階。</param>
	/// <returns>不透明度。件数が多いほど濃くなります。</returns>
	public static double GetCellOpacity(int level) {
		return level switch {
			1 => 0.35,
			2 => 0.55,
			3 => 0.75,
			_ => 1,
		};
	}

	/// <summary>
	/// 段階に合わせてマスを作り直します。
	/// </summary>
	private void UpdateCells() {
		this.Children.Clear();
		foreach (var level in this.Levels ?? []) {
			this.Children.Add(level is { } value
				? new Border { Style = GetCellStyle(value), Opacity = GetCellOpacity(value) }
				: new Border());
		}
	}

	/// <inheritdoc />
	protected override Size MeasureOverride(Size availableSize) {
		foreach (var child in this.Children) {
			child.Measure(availableSize);
		}
		// 大きさは親が決める
		return new Size(0, 0);
	}

	/// <inheritdoc />
	protected override Size ArrangeOverride(Size finalSize) {
		var width = Math.Max(0, (finalSize.Width - (Spacing * (Columns - 1))) / Columns);
		var height = Math.Max(0, (finalSize.Height - (Spacing * (Rows - 1))) / Rows);
		for (var i = 0; i < this.Children.Count; i++) {
			this.Children[i].Arrange(new Rect(i % Columns * (width + Spacing), i / Columns * (height + Spacing), width, height));
		}
		return finalSize;
	}
}