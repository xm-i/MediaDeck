using MediaDeck.ViewModels.Panes.DetailPanes;

namespace MediaDeck.ViewModels.Panes.ViewerPanes;

/// <summary>
/// 表示中のページの情報として、サイドバーに並べる内容。
/// </summary>
/// <param name="Properties">ファイル名・解像度・ファイルサイズ。</param>
/// <param name="Metadata">メタデータ。</param>
public sealed record PreviewPageInfoContent(IReadOnlyList<MetadataDetailItem> Properties, IReadOnlyList<MetadataDetailItem> Metadata) {
	/// <summary>
	/// メタデータが 1 件もないかどうか。
	/// </summary>
	public bool HasNoMetadata {
		get {
			return this.Metadata.Count == 0;
		}
	}
}