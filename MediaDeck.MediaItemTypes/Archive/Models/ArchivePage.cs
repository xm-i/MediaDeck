using System.Threading;
using System.Threading.Tasks;
using MediaDeck.Composition.Interfaces.MediaItemTypes.Models;
using MediaDeck.Composition.Objects;

namespace MediaDeck.MediaItemTypes.Archive.Models;

/// <summary>
/// ビューアに表示しているアーカイブの 1 ページ。同じセッションの同じページは、等しいとみなします。
/// </summary>
/// <param name="Session">ページを読むセッション。</param>
/// <param name="PageIndex">ページ番号（0 始まり）。</param>
public sealed record ArchivePage(ArchivePageSession Session, int PageIndex) : IPreviewPage {
	/// <inheritdoc />
	public Task<PreviewPageInfo> ReadInfoAsync(CancellationToken cancellationToken = default) {
		return this.Session.ReadPageInfoAsync(this.PageIndex, cancellationToken);
	}
}