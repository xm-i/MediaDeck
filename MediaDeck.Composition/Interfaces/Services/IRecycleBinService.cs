namespace MediaDeck.Composition.Interfaces.Services;

/// <summary>
/// ファイルを OS のごみ箱へ移動するサービスインターフェース。
/// </summary>
public interface IRecycleBinService {
	/// <summary>
	/// 指定したファイルをごみ箱へ移動し、実際に元の場所から無くなったパスを返します。
	/// 使用中などで移動できなかったファイルは戻り値に含まれません。
	/// </summary>
	/// <param name="paths">移動するファイルのフルパス一覧。</param>
	/// <returns>元の場所から無くなったファイルのパス一覧。</returns>
	public IReadOnlyList<string> MoveToRecycleBin(IReadOnlyList<string> paths);
}