using System.Collections.Generic;

namespace MediaDeck.MediaItemTypes.Base.Models;

/// <summary>
/// 並べた画像の拡大・移動を連動させるために、全画像で共有する表示位置と、画像ごとのずれを管理します。
/// 連動をオフにして動かした分は、その画像のずれとして覚え、オンに戻したあともずれを保ったまま連動させます。
/// </summary>
/// <typeparam name="TKey">画像を区別するキーの型。</typeparam>
public sealed class ImageViewLink<TKey> where TKey : notnull {
	/// <summary>
	/// 位置や拡大率が変わったとみなす差。計算の誤差を変化と間違えないようにするために使う。
	/// </summary>
	private const double ChangeTolerance = 1e-9;

	private readonly Dictionary<TKey, ImageViewOffset> _offsets = [];
	private ImageViewState _shared = ImageViewState.Fit;

	/// <summary>
	/// 指定した画像に映す表示位置を取得します。
	/// 画像の端を超えた位置を返すことがあるため、表示する側で端に合わせてください。
	/// </summary>
	/// <param name="key">画像のキー。</param>
	/// <returns>表示位置と拡大率。</returns>
	public ImageViewState GetState(TKey key) {
		var offset = this.GetOffset(key);
		return new(
			this._shared.ZoomFactor * offset.ZoomRatio,
			this._shared.CenterX + offset.X,
			this._shared.CenterY + offset.Y);
	}

	/// <summary>
	/// 画像が操作されたことを伝えます。連動中は全画像の表示位置を合わせ、連動していないときはその画像のずれとして覚えます。
	/// 連動中に全体表示へ戻したときは、すべての画像のずれをなくします。
	/// </summary>
	/// <remarks>
	/// 縦横比が違うと、同じ拡大率でも片方の画像だけ横（または縦）に動かせないことがあります。
	/// 動かせない向きの位置をほかの画像へ伝えて引き戻さないよう、操作で変わった項目だけを反映します。
	/// </remarks>
	/// <param name="key">操作された画像のキー。</param>
	/// <param name="previous">操作前の表示位置。</param>
	/// <param name="current">操作後の表示位置。</param>
	/// <param name="isLinked">連動中かどうか。</param>
	public void Move(TKey key, ImageViewState previous, ImageViewState current, bool isLinked) {
		var isZoomChanged = IsChanged(previous.ZoomFactor, current.ZoomFactor);
		var isXChanged = IsChanged(previous.CenterX, current.CenterX);
		var isYChanged = IsChanged(previous.CenterY, current.CenterY);
		var offset = this.GetOffset(key);

		if (!isLinked) {
			this._offsets[key] = new(
				isZoomChanged ? current.ZoomFactor / this._shared.ZoomFactor : offset.ZoomRatio,
				isXChanged ? current.CenterX - this._shared.CenterX : offset.X,
				isYChanged ? current.CenterY - this._shared.CenterY : offset.Y);
			return;
		}

		if (current.IsFit) {
			this._offsets.Clear();
			this._shared = ImageViewState.Fit;
			return;
		}

		this._shared = new(
			isZoomChanged ? current.ZoomFactor / offset.ZoomRatio : this._shared.ZoomFactor,
			isXChanged ? current.CenterX - offset.X : this._shared.CenterX,
			isYChanged ? current.CenterY - offset.Y : this._shared.CenterY);
	}

	/// <summary>
	/// 画像のずれを取得します。
	/// </summary>
	/// <param name="key">画像のキー。</param>
	/// <returns>画像のずれ。まだずらしていない画像では、ずれなし。</returns>
	private ImageViewOffset GetOffset(TKey key) {
		return this._offsets.TryGetValue(key, out var offset) ? offset : ImageViewOffset.None;
	}

	/// <summary>
	/// 値が変わったかどうかを判定します。
	/// </summary>
	/// <param name="previous">操作前の値。</param>
	/// <param name="current">操作後の値。</param>
	/// <returns>変わった場合は <c>true</c>。</returns>
	private static bool IsChanged(double previous, double current) {
		return Math.Abs(current - previous) > ChangeTolerance;
	}

	/// <summary>
	/// 共有する表示位置からの、画像ごとのずれ。
	/// </summary>
	/// <param name="ZoomRatio">拡大率の比。</param>
	/// <param name="X">横の位置の差。</param>
	/// <param name="Y">縦の位置の差。</param>
	private readonly record struct ImageViewOffset(double ZoomRatio, double X, double Y) {
		/// <summary>
		/// ずれなし。
		/// </summary>
		public static readonly ImageViewOffset None = new(1.0, 0.0, 0.0);
	}
}