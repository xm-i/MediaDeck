namespace MediaDeck.Composition.Interfaces.Tags;

/// <summary>
/// タグを統合する前に見せる、統合で変わる内容。
/// </summary>
/// <param name="Plan">エイリアスと親子関係の内容</param>
/// <param name="SourceFileCount">消えるタグが付いているファイルの数</param>
/// <param name="TargetFileCount">統合先のタグが付いているファイルの数</param>
/// <param name="SharedFileCount">両方のタグが付いているファイルの数</param>
public sealed record TagMergePreview(TagMergePlan Plan, int SourceFileCount, int TargetFileCount, int SharedFileCount) {
	/// <summary>
	/// 統合後に、統合先のタグが付くファイルの数
	/// </summary>
	public int MergedFileCount {
		get {
			return this.SourceFileCount + this.TargetFileCount - this.SharedFileCount;
		}
	}
}