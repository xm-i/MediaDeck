namespace MediaDeck.Composition.Enum;

/// <summary>
/// LAN 内 Web ビューアに設定したドメイン名を、この PC から名前解決して確認した結果
/// </summary>
public enum WebViewerHostNameCheckStatus {
	/// <summary>
	/// ドメイン名が設定されていないため確認していない
	/// </summary>
	NotChecked,

	/// <summary>
	/// この PC の LAN 内の IP アドレスのいずれかを指している
	/// </summary>
	Matched,

	/// <summary>
	/// この PC からは名前解決できなかった（IPv4 アドレスが見つからない、または時間内に応答がない）
	/// </summary>
	NotResolved,

	/// <summary>
	/// この PC の LAN 内の IP アドレスとは別の IP アドレスを指している（リバースプロキシなどの構成では正常）
	/// </summary>
	Mismatched
}