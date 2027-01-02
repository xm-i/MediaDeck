using MediaDeck.Composition.Interfaces.MediaItemTypes.Models;

namespace MediaDeck.MediaItemTypes.UI.Base.Views;

/// <summary>
/// 表示中のページの情報（アーカイブ内のファイルのメタデータなど）を読み取れるプレビューが実装するインターフェース。
/// </summary>
public interface IPageInfoPreview {
	/// <summary>
	/// 表示中のページを取得します。まだページを表示していない場合は <c>null</c> です。
	/// </summary>
	public IPreviewPage? CurrentPage {
		get;
	}

	/// <summary>
	/// <see cref="CurrentPage"/> が変わったときに発生します。
	/// </summary>
	public event EventHandler? CurrentPageChanged;
}