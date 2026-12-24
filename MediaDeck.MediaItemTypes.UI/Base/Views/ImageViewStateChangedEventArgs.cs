using MediaDeck.MediaItemTypes.Base.Models;

namespace MediaDeck.MediaItemTypes.UI.Base.Views;

/// <summary>
/// 利用者の操作で、画像の表示位置か拡大率が変わったときのイベント引数。
/// </summary>
/// <param name="previous">操作前の表示位置と拡大率。</param>
/// <param name="current">操作後の表示位置と拡大率。</param>
public sealed class ImageViewStateChangedEventArgs(ImageViewState previous, ImageViewState current) : EventArgs {
	/// <summary>
	/// 操作前の表示位置と拡大率を取得します。
	/// </summary>
	public ImageViewState Previous {
		get;
	} = previous;

	/// <summary>
	/// 操作後の表示位置と拡大率を取得します。
	/// </summary>
	public ImageViewState Current {
		get;
	} = current;
}