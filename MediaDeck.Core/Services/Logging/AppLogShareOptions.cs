namespace MediaDeck.Core.Services.Logging;

/// <summary>
/// ログをコピー・共有用に整形するときのオプション
/// </summary>
public record AppLogShareOptions {
	/// <summary>
	/// ユーザー名を伏せるかどうか
	/// </summary>
	public bool MaskUserInformation {
		get;
		init;
	} = true;

	/// <summary>
	/// 伏せる対象のユーザープロファイルのパス
	/// </summary>
	public string? UserProfilePath {
		get;
		init;
	}

	/// <summary>
	/// 先頭に添える環境情報。<c>null</c> または空の場合は添えない
	/// </summary>
	public string? EnvironmentInfo {
		get;
		init;
	}
}