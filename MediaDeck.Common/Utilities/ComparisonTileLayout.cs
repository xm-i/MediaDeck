namespace MediaDeck.Common.Utilities;

/// <summary>
/// 画像を並べて比較するときの、タイルの並べ方を決めます。
/// 画像同士を同じ条件で見比べられるよう、タイルはすべて同じ大きさにします。
/// </summary>
public static class ComparisonTileLayout {
	/// <summary>
	/// 画像がいちばん大きく映る列数を選びます。同じ大きさになる場合は、列が多い（横に並ぶ）ほうを選びます。
	/// </summary>
	/// <param name="aspectRatios">各画像の縦横比（幅 ÷ 高さ）。</param>
	/// <param name="width">並べる領域の幅。</param>
	/// <param name="height">並べる領域の高さ。</param>
	/// <param name="captionHeight">各タイルで、画像の下の説明に使う高さ。</param>
	/// <param name="spacing">タイルの間隔。</param>
	/// <returns>列数。画像がない場合は 0。どう並べても画像が映らないほど狭い場合は、横一列にする列数。</returns>
	public static int SelectColumnCount(IReadOnlyList<double> aspectRatios, double width, double height, double captionHeight, double spacing) {
		ArgumentNullException.ThrowIfNull(aspectRatios);
		var bestColumns = aspectRatios.Count;
		var bestArea = 0d;
		for (var columns = aspectRatios.Count; columns >= 1; columns--) {
			var (tileWidth, tileHeight) = GetTileSize(aspectRatios.Count, columns, width, height, spacing);
			var area = aspectRatios.Sum(ratio => GetDisplayedArea(ratio, tileWidth, tileHeight - captionHeight));
			// 計算の誤差で列の少ないほうへ替わらないよう、はっきり大きくなるときだけ替える
			if (area > bestArea * 1.001) {
				bestArea = area;
				bestColumns = columns;
			}
		}
		return bestColumns;
	}

	/// <summary>
	/// 必要な行数を取得します。
	/// </summary>
	/// <param name="count">タイルの数。</param>
	/// <param name="columns">列数。</param>
	/// <returns>行数。</returns>
	public static int GetRowCount(int count, int columns) {
		return columns <= 0 ? 0 : (count + columns - 1) / columns;
	}

	/// <summary>
	/// 1 枚のタイルの大きさを取得します。
	/// </summary>
	/// <param name="count">タイルの数。</param>
	/// <param name="columns">列数。</param>
	/// <param name="width">並べる領域の幅。</param>
	/// <param name="height">並べる領域の高さ。</param>
	/// <param name="spacing">タイルの間隔。</param>
	/// <returns>タイルの幅と高さ。並べられない場合は 0。</returns>
	public static (double Width, double Height) GetTileSize(int count, int columns, double width, double height, double spacing) {
		var rows = GetRowCount(count, columns);
		return rows == 0
			? (0, 0)
			: (GetLength(width, columns, spacing), GetLength(height, rows, spacing));
	}

	/// <summary>
	/// 間隔を除いた長さを等分します。
	/// </summary>
	/// <param name="total">全体の長さ。</param>
	/// <param name="divisions">分ける数。</param>
	/// <param name="spacing">間隔。</param>
	/// <returns>1 つ分の長さ。</returns>
	private static double GetLength(double total, int divisions, double spacing) {
		return Math.Max(0, (total - (spacing * (divisions - 1))) / divisions);
	}

	/// <summary>
	/// 縦横比を保って領域に収めたときの、画像の面積を求めます。
	/// </summary>
	/// <param name="aspectRatio">縦横比（幅 ÷ 高さ）。</param>
	/// <param name="width">領域の幅。</param>
	/// <param name="height">領域の高さ。</param>
	/// <returns>画像の面積。</returns>
	private static double GetDisplayedArea(double aspectRatio, double width, double height) {
		if (width <= 0 || height <= 0 || aspectRatio <= 0 || !double.IsFinite(aspectRatio)) {
			return 0;
		}
		var displayedWidth = Math.Min(width, height * aspectRatio);
		return displayedWidth * displayedWidth / aspectRatio;
	}
}