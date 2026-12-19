namespace MediaDeck.Composition.Objects;

/// <summary>
/// LAN 内 Web ビューアの HTTPS で使う証明書の情報
/// </summary>
/// <param name="Thumbprint">拇印</param>
/// <param name="Subject">サブジェクト</param>
/// <param name="DnsNames">証明書の対象のドメイン名（サブジェクト代替名）</param>
/// <param name="IpAddresses">証明書の対象の IP アドレス（サブジェクト代替名）</param>
/// <param name="NotBefore">有効期間の開始日時</param>
/// <param name="NotAfter">有効期間の終了日時</param>
/// <param name="IsSelfSigned">自己署名証明書かどうか（ブラウザに警告が表示される）</param>
public sealed record WebViewerCertificateInfo(
	string Thumbprint,
	string Subject,
	IReadOnlyList<string> DnsNames,
	IReadOnlyList<string> IpAddresses,
	DateTimeOffset NotBefore,
	DateTimeOffset NotAfter,
	bool IsSelfSigned);