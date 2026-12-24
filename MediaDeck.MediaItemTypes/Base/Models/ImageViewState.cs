namespace MediaDeck.MediaItemTypes.Base.Models;

/// <summary>
/// 画像の表示位置と拡大率を、画像の解像度や表示領域の大きさに左右されない形で表します。
/// 並べて比較するとき、ほかの画像にも同じ部分を映すために使います。
/// </summary>
/// <param name="ZoomFactor">拡大率（1 が全体表示）。</param>
/// <param name="CenterX">表示領域の中央に映っている位置の、画像の幅に対する割合（0 が左端、1 が右端）。</param>
/// <param name="CenterY">表示領域の中央に映っている位置の、画像の高さに対する割合（0 が上端、1 が下端）。</param>
public readonly record struct ImageViewState(double ZoomFactor, double CenterX, double CenterY) {
	/// <summary>
	/// 全体表示とみなす拡大率の誤差。
	/// </summary>
	public const double FitTolerance = 0.01;

	/// <summary>
	/// 画像全体を中央に表示した状態。
	/// </summary>
	public static readonly ImageViewState Fit = new(1.0, 0.5, 0.5);

	/// <summary>
	/// 全体表示かどうかを取得します。
	/// </summary>
	public bool IsFit {
		get {
			return this.ZoomFactor <= 1 + FitTolerance;
		}
	}

	/// <summary>
	/// 表示領域の中央を原点とした画像の移動量から、表示位置を求めます。
	/// </summary>
	/// <param name="zoomFactor">拡大率（1 が全体表示）。</param>
	/// <param name="translateX">横の移動量。</param>
	/// <param name="translateY">縦の移動量。</param>
	/// <param name="imageWidth">全体表示での画像の幅。</param>
	/// <param name="imageHeight">全体表示での画像の高さ。</param>
	/// <returns>表示位置と拡大率。画像の大きさがまだ決まっていない場合は、中央を表示しているものとします。</returns>
	public static ImageViewState FromTranslation(double zoomFactor, double translateX, double translateY, double imageWidth, double imageHeight) {
		return new(
			zoomFactor,
			ToCenter(translateX, imageWidth * zoomFactor),
			ToCenter(translateY, imageHeight * zoomFactor));
	}

	/// <summary>
	/// この表示位置にするための、表示領域の中央を原点とした画像の移動量を求めます。
	/// 画像の端が表示領域の内側に入るかどうかは考慮しません。
	/// </summary>
	/// <param name="imageWidth">全体表示での画像の幅。</param>
	/// <param name="imageHeight">全体表示での画像の高さ。</param>
	/// <returns>横と縦の移動量。</returns>
	public (double X, double Y) ToTranslation(double imageWidth, double imageHeight) {
		return ((0.5 - this.CenterX) * imageWidth * this.ZoomFactor, (0.5 - this.CenterY) * imageHeight * this.ZoomFactor);
	}

	/// <summary>
	/// 移動量を、画像の中の位置の割合に変換します。
	/// </summary>
	/// <param name="translate">移動量。</param>
	/// <param name="zoomedLength">拡大後の画像の長さ。</param>
	/// <returns>表示領域の中央に映っている位置の割合。</returns>
	private static double ToCenter(double translate, double zoomedLength) {
		return zoomedLength > 0 ? 0.5 - (translate / zoomedLength) : 0.5;
	}
}