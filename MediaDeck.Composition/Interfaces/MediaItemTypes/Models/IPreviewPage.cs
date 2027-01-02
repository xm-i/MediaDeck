using MediaDeck.Composition.Objects;

namespace MediaDeck.Composition.Interfaces.MediaItemTypes.Models;

/// <summary>
/// ビューアに表示しているページ。必要になったときに、そのページの情報を読み取れます。
/// </summary>
public interface IPreviewPage {
	/// <summary>
	/// ページの情報を読み取ります。時間のかかる処理は UI スレッドの外で行います。
	/// </summary>
	/// <param name="cancellationToken">キャンセルトークン。</param>
	/// <returns>ページの情報。</returns>
	public Task<PreviewPageInfo> ReadInfoAsync(CancellationToken cancellationToken = default);
}