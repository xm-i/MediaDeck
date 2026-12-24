using MediaDeck.MediaItemTypes.Base.Models;

namespace MediaDeck.MediaItemTypes.UI.Base.Views;

/// <summary>
/// 表示位置と拡大率を、ほかの画像と連動できる画像プレビュー。画像を並べて比較する画面で使います。
/// </summary>
public interface ILinkableImagePreview {
	/// <summary>
	/// ホイールやドラッグなど、利用者の操作で表示位置か拡大率が変わったことを通知します。
	/// <see cref="ApplyViewState"/> で合わせたときには通知しません。
	/// </summary>
	public event EventHandler<ImageViewStateChangedEventArgs>? ViewStateChanged;

	/// <summary>
	/// 表示位置と拡大率を合わせます。画像の端を超える位置は、端までに制限して表示します。
	/// </summary>
	/// <param name="state">合わせる表示位置と拡大率。</param>
	public void ApplyViewState(ImageViewState state);
}