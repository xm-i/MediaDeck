namespace MediaDeck.Composition.Stores;

/// <summary>
/// 設定ファイルや状態ファイルが存在するのに読み込めない場合にスローされる例外です。
/// 既定値のまま起動を続けて、あとの保存で元の内容を上書きしてしまうことを防ぐために使用します。
/// </summary>
public sealed class StoreFileUnreadableException : Exception {
	/// <summary>
	/// 読み込めなかったファイルのパスを取得します。
	/// </summary>
	public string FilePath {
		get;
	}

	/// <summary>
	/// <see cref="StoreFileUnreadableException"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="filePath">読み込めなかったファイルのパス。</param>
	/// <param name="innerException">読み込みで発生した例外。</param>
	public StoreFileUnreadableException(string filePath, Exception innerException)
		: base($"The file exists but could not be read: {filePath}", innerException) {
		this.FilePath = filePath;
	}
}