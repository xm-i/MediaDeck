namespace MediaDeck.MediaItemTypes.UI.Base.Views;

/// <summary>
/// ページをめくれるプレビュー（アーカイブなど）が実装するインターフェース。
/// 詳細ビューアは PageUp / PageDown をこのインターフェースに渡します。
/// </summary>
public interface IPagedPreview {
	/// <summary>
	/// ページを進めます（負の値なら戻します）。
	/// </summary>
	/// <param name="delta">進めるページ数。</param>
	/// <returns>めくれるページがあり、操作を受け付けた場合は true。</returns>
	public bool MovePage(int delta);
}