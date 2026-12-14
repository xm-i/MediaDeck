namespace MediaDeck.MediaItemTypes.UI.Base.Views;

/// <summary>
/// 再生位置を前後へ動かせるプレビュー（動画など）が実装するインターフェース。
/// 詳細ビューアは Shift + ← / → をこのインターフェースに渡します。
/// </summary>
public interface ISeekablePreview {
	/// <summary>
	/// 再生位置を指定した時間だけ進めます（負の値なら戻します）。
	/// </summary>
	/// <param name="delta">進める時間。</param>
	/// <returns>操作を受け付けた場合は true。</returns>
	public bool SkipBy(TimeSpan delta);
}