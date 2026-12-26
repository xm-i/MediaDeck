namespace MediaDeck.Composition.Startup;

/// <summary>
/// データの保存先のフォルダーを作れない場合（ドライブが接続されていない、書き込めないなど）の例外です。
/// </summary>
/// <param name="baseDirectory">使えなかった保存先のパス。</param>
/// <param name="innerException">フォルダーの作成で発生した例外。</param>
public sealed class BaseDirectoryUnavailableException(string baseDirectory, Exception innerException)
	: Exception($"The base directory is not available: {baseDirectory}", innerException) {
	/// <summary>
	/// 使えなかった保存先のパスを取得します。
	/// </summary>
	public string BaseDirectory {
		get;
	} = baseDirectory;
}