namespace MediaDeck.ViewModels.Panes.RepositoryPanes;

/// <summary>
/// 左ペインの「履歴」タブに並べるファイル。
/// </summary>
/// <param name="ViewHistoryId">最後に開いた記録の ID。</param>
/// <param name="MediaItemId">メディアアイテムの ID。</param>
/// <param name="FilePath">ファイルパス。</param>
/// <param name="FileName">表示するファイル名。</param>
/// <param name="ViewedTimeText">表示用の、最後に開いた日時。</param>
/// <param name="ThumbnailUri">サムネイルの URI。ない場合は <c>null</c>。</param>
public sealed record ViewHistoryItem(long ViewHistoryId, long MediaItemId, string FilePath, string FileName, string ViewedTimeText, string? ThumbnailUri) {
	/// <summary>
	/// ファイル名と最後に開いた日時を返します。スクリーンリーダーは、一覧の項目としてこの文字列を読み上げます。
	/// </summary>
	/// <returns>ファイル名と最後に開いた日時。</returns>
	public override string ToString() {
		return $"{this.FileName} {this.ViewedTimeText}";
	}
}