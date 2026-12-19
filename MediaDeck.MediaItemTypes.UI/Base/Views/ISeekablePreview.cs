namespace MediaDeck.MediaItemTypes.UI.Base.Views;

/// <summary>
/// 再生位置を前後へ動かせるプレビュー（動画など）が実装するインターフェース。
/// 詳細ビューアは Shift + ← / → と「サムネイルの位置から再生」をこのインターフェースに渡します。
/// </summary>
public interface ISeekablePreview {
	/// <summary>
	/// 再生位置を指定した時間だけ進めます（負の値なら戻します）。
	/// </summary>
	/// <param name="delta">進める時間。</param>
	/// <returns>操作を受け付けた場合は true。</returns>
	public bool SkipBy(TimeSpan delta);

	/// <summary>
	/// 指定した位置から再生を始めます。
	/// </summary>
	/// <param name="position">再生を始める位置。</param>
	/// <returns>操作を受け付けた場合は true。</returns>
	public bool PlayFrom(TimeSpan position);
}