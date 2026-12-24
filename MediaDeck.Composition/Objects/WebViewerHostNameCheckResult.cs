using MediaDeck.Composition.Enum;

namespace MediaDeck.Composition.Objects;

/// <summary>
/// LAN 内 Web ビューアに設定したドメイン名を、この PC から名前解決して確認した結果
/// </summary>
/// <param name="Status">確認の結果</param>
/// <param name="ResolvedAddresses">名前解決で得た IPv4 アドレス。名前解決できなかった場合は空</param>
public sealed record WebViewerHostNameCheckResult(
	WebViewerHostNameCheckStatus Status,
	IReadOnlyList<string> ResolvedAddresses);