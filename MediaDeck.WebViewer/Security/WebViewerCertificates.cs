using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using MediaDeck.Composition.Objects;

namespace MediaDeck.WebViewer.Security;

/// <summary>
/// HTTPS で使う証明書の作成・読み込み・判定を行うヘルパー
/// </summary>
internal static class WebViewerCertificates {
	/// <summary>
	/// 自己署名証明書の有効日数（iOS が受け付ける TLS サーバー証明書の上限の 825 日）
	/// </summary>
	public const int SelfSignedValidityDays = 825;

	/// <summary>
	/// 読み込む証明書・秘密鍵のファイルの大きさの上限（バイト）
	/// </summary>
	public const long MaxFileSize = 1024 * 1024;

	/// <summary>
	/// 自己署名証明書の鍵長
	/// </summary>
	private const int RsaKeySize = 2048;

	/// <summary>
	/// サブジェクト代替名の拡張の OID
	/// </summary>
	private const string SubjectAlternativeNameOid = "2.5.29.17";

	/// <summary>
	/// TLS サーバー認証の拡張キー使用法の OID
	/// </summary>
	private const string ServerAuthenticationOid = "1.3.6.1.5.5.7.3.1";

	/// <summary>
	/// 自己署名証明書のサブジェクトに使う名前
	/// </summary>
	private const string DefaultCommonName = "MediaDeck Web Viewer";

	/// <summary>
	/// 指定したドメイン名・IP アドレスを対象にした、TLS サーバー用の自己署名証明書を作成します。
	/// </summary>
	/// <param name="dnsNames">対象のドメイン名</param>
	/// <param name="ipAddresses">対象の IP アドレス</param>
	/// <param name="now">現在日時</param>
	/// <returns>秘密鍵付きの証明書</returns>
	public static X509Certificate2 CreateSelfSigned(IEnumerable<string> dnsNames, IEnumerable<IPAddress> ipAddresses, DateTimeOffset now) {
		var dnsNameList = dnsNames
			.Where(x => Uri.CheckHostName(x) == UriHostNameType.Dns)
			.Distinct(StringComparer.OrdinalIgnoreCase)
			.ToList();
		var ipAddressList = ipAddresses.Distinct().ToList();

		var subject = new X500DistinguishedNameBuilder();
		subject.AddCommonName(dnsNameList.FirstOrDefault() ?? DefaultCommonName);
		subject.AddOrganizationName("MediaDeck");

		using var rsa = RSA.Create(RsaKeySize);
		var request = new CertificateRequest(subject.Build(), rsa, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
		request.CertificateExtensions.Add(new X509BasicConstraintsExtension(false, false, 0, true));
		request.CertificateExtensions.Add(new X509KeyUsageExtension(X509KeyUsageFlags.DigitalSignature | X509KeyUsageFlags.KeyEncipherment, true));
		request.CertificateExtensions.Add(new X509EnhancedKeyUsageExtension([new Oid(ServerAuthenticationOid)], false));
		request.CertificateExtensions.Add(new X509SubjectKeyIdentifierExtension(request.PublicKey, false));

		var alternativeNames = new SubjectAlternativeNameBuilder();
		foreach (var dnsName in dnsNameList) {
			alternativeNames.AddDnsName(dnsName);
		}
		foreach (var ipAddress in ipAddressList) {
			alternativeNames.AddIpAddress(ipAddress);
		}
		request.CertificateExtensions.Add(alternativeNames.Build());

		// 時計のずれで「まだ有効でない」と判定されないよう、開始を 1 日前にする
		return request.CreateSelfSigned(now.AddDays(-1), now.AddDays(SelfSignedValidityDays));
	}

	/// <summary>
	/// 証明書のファイル（PFX / PKCS#12、または PEM）を秘密鍵付きで読み込みます。
	/// </summary>
	/// <param name="certificatePath">証明書のファイルのパス</param>
	/// <param name="privateKeyPath">秘密鍵の PEM ファイルのパス。証明書のファイルに含まれる場合は <c>null</c></param>
	/// <param name="password">ファイルのパスワード。ない場合は <c>null</c></param>
	/// <returns>秘密鍵付きの証明書</returns>
	/// <exception cref="WebViewerCertificateException">読み込めない、または秘密鍵がない場合</exception>
	public static X509Certificate2 LoadFromFile(string certificatePath, string? privateKeyPath, string? password) {
		EnsureFileSize(certificatePath);
		if (privateKeyPath != null) {
			EnsureFileSize(privateKeyPath);
		}
		var certificate = IsPkcs12File(certificatePath)
			? LoadPkcs12(certificatePath, password)
			: LoadPem(certificatePath, privateKeyPath, password);
		if (!certificate.HasPrivateKey) {
			certificate.Dispose();
			throw new WebViewerCertificateException(WebViewerCertificateError.NoPrivateKey);
		}
		return certificate;
	}

	/// <summary>
	/// PFX / PKCS#12 形式のファイルかどうかを拡張子で判定します。
	/// </summary>
	/// <param name="path">ファイルのパス</param>
	/// <returns>PFX / PKCS#12 形式の場合は true</returns>
	public static bool IsPkcs12File(string path) {
		var extension = Path.GetExtension(path);
		return extension.Equals(".pfx", StringComparison.OrdinalIgnoreCase) || extension.Equals(".p12", StringComparison.OrdinalIgnoreCase);
	}

	/// <summary>
	/// PEM 形式のファイルに秘密鍵が含まれるかどうかを判定します。
	/// </summary>
	/// <param name="path">ファイルのパス</param>
	/// <returns>秘密鍵が含まれる場合は true</returns>
	public static bool PemContainsPrivateKey(string path) {
		EnsureFileSize(path);
		return File.ReadAllText(path).Contains("PRIVATE KEY-----", StringComparison.Ordinal);
	}

	/// <summary>
	/// 証明書から画面に表示する情報を取り出します。
	/// </summary>
	/// <param name="certificate">証明書</param>
	/// <returns>証明書の情報</returns>
	public static WebViewerCertificateInfo GetInfo(X509Certificate2 certificate) {
		var dnsNames = new List<string>();
		var ipAddresses = new List<string>();
		foreach (var extension in certificate.Extensions) {
			if (extension.Oid?.Value != SubjectAlternativeNameOid) {
				continue;
			}
			var alternativeNames = new X509SubjectAlternativeNameExtension(extension.RawData, extension.Critical);
			dnsNames.AddRange(alternativeNames.EnumerateDnsNames());
			ipAddresses.AddRange(alternativeNames.EnumerateIPAddresses().Select(x => x.ToString()));
		}
		return new WebViewerCertificateInfo(
			certificate.Thumbprint,
			certificate.Subject,
			dnsNames,
			ipAddresses,
			new DateTimeOffset(certificate.NotBefore.ToUniversalTime(), TimeSpan.Zero),
			new DateTimeOffset(certificate.NotAfter.ToUniversalTime(), TimeSpan.Zero),
			certificate.SubjectName.RawData.AsSpan().SequenceEqual(certificate.IssuerName.RawData));
	}

	/// <summary>
	/// 証明書の対象（サブジェクト代替名）に指定したホストが含まれるかどうかを判定します。
	/// </summary>
	/// <remarks>
	/// ブラウザと同様に、ワイルドカード（<c>*.example.com</c>）は 1 階層だけに一致させます。サブジェクトの CN は見ません。
	/// </remarks>
	/// <param name="certificate">証明書の情報</param>
	/// <param name="host">ホスト（ドメイン名または IP アドレス）</param>
	/// <returns>含まれる場合は true</returns>
	public static bool Covers(WebViewerCertificateInfo certificate, string host) {
		if (IPAddress.TryParse(host, out var address)) {
			return certificate.IpAddresses.Any(x => IPAddress.TryParse(x, out var candidate) && candidate.Equals(address));
		}
		return certificate.DnsNames.Any(x => MatchesDnsName(x, host));
	}

	/// <summary>
	/// 自己署名証明書の対象にするドメイン名を作ります。
	/// </summary>
	/// <param name="hostName">設定したドメイン名（ない場合は空）</param>
	/// <param name="machineName">この PC の名前</param>
	/// <returns>対象のドメイン名（設定したドメイン名、PC の名前、mDNS の名前、localhost の順）</returns>
	public static IReadOnlyList<string> CreateDnsNames(string hostName, string machineName) {
		var names = new List<string>();
		if (Uri.CheckHostName(hostName) == UriHostNameType.Dns) {
			names.Add(hostName);
		}
		var machine = machineName.ToLowerInvariant();
		if (Uri.CheckHostName(machine) == UriHostNameType.Dns) {
			names.Add(machine);
			names.Add($"{machine}.local");
		}
		names.Add("localhost");
		return names.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
	}

	/// <summary>
	/// 自己署名証明書の対象にする IP アドレスを作ります。
	/// </summary>
	/// <param name="hostName">設定したドメイン名（IPv4 アドレスの場合は対象に含める）</param>
	/// <param name="lanAddresses">この PC の LAN 内 IP アドレス</param>
	/// <returns>対象の IP アドレス</returns>
	public static IReadOnlyList<IPAddress> CreateIpAddresses(string hostName, IEnumerable<IPAddress> lanAddresses) {
		var addresses = new List<IPAddress>();
		if (IPAddress.TryParse(hostName, out var hostAddress) && hostAddress.AddressFamily == AddressFamily.InterNetwork) {
			addresses.Add(hostAddress);
		}
		addresses.AddRange(lanAddresses);
		addresses.Add(IPAddress.Loopback);
		return addresses.Distinct().ToList();
	}

	/// <summary>
	/// 証明書のドメイン名がホストに一致するかどうかを判定します。
	/// </summary>
	/// <param name="pattern">証明書のドメイン名（ワイルドカードを含む場合がある）</param>
	/// <param name="host">ホスト</param>
	/// <returns>一致する場合は true</returns>
	private static bool MatchesDnsName(string pattern, string host) {
		var normalizedHost = host.TrimEnd('.');
		var normalizedPattern = pattern.TrimEnd('.');
		if (!normalizedPattern.StartsWith("*.", StringComparison.Ordinal)) {
			return normalizedPattern.Equals(normalizedHost, StringComparison.OrdinalIgnoreCase);
		}
		var suffix = normalizedPattern[1..];
		var firstDot = normalizedHost.IndexOf('.');
		return firstDot > 0 && normalizedHost[firstDot..].Equals(suffix, StringComparison.OrdinalIgnoreCase);
	}

	/// <summary>
	/// PFX / PKCS#12 形式のファイルを読み込みます。
	/// </summary>
	/// <param name="path">ファイルのパス</param>
	/// <param name="password">パスワード</param>
	/// <returns>証明書</returns>
	private static X509Certificate2 LoadPkcs12(string path, string? password) {
		try {
			// Windows の証明書ストアへ保存し直すため、秘密鍵をエクスポートできるようにする
			return X509CertificateLoader.LoadPkcs12FromFile(path, password, X509KeyStorageFlags.Exportable);
		} catch (CryptographicException ex) {
			throw new WebViewerCertificateException(WebViewerCertificateError.InvalidFileOrPassword, ex);
		}
	}

	/// <summary>
	/// PEM 形式の証明書と秘密鍵を読み込みます。
	/// </summary>
	/// <param name="certificatePath">証明書のファイルのパス</param>
	/// <param name="privateKeyPath">秘密鍵のファイルのパス。証明書のファイルに含まれる場合は <c>null</c></param>
	/// <param name="password">暗号化された秘密鍵のパスワード</param>
	/// <returns>証明書</returns>
	private static X509Certificate2 LoadPem(string certificatePath, string? privateKeyPath, string? password) {
		var keyPath = privateKeyPath ?? certificatePath;
		string keyText;
		try {
			keyText = File.ReadAllText(keyPath);
		} catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) {
			throw new WebViewerCertificateException(WebViewerCertificateError.InvalidFileOrPassword, ex);
		}
		if (!keyText.Contains("PRIVATE KEY-----", StringComparison.Ordinal)) {
			throw new WebViewerCertificateException(WebViewerCertificateError.NoPrivateKey);
		}
		var isEncrypted = keyText.Contains("-----BEGIN ENCRYPTED PRIVATE KEY-----", StringComparison.Ordinal);
		if (isEncrypted && string.IsNullOrEmpty(password)) {
			throw new WebViewerCertificateException(WebViewerCertificateError.PasswordRequired);
		}
		try {
			return isEncrypted
				? X509Certificate2.CreateFromEncryptedPemFile(certificatePath, password, privateKeyPath)
				: X509Certificate2.CreateFromPemFile(certificatePath, privateKeyPath);
		} catch (CryptographicException ex) {
			throw new WebViewerCertificateException(WebViewerCertificateError.InvalidFileOrPassword, ex);
		}
	}

	/// <summary>
	/// ファイルが大きすぎないことを確かめます。
	/// </summary>
	/// <param name="path">ファイルのパス</param>
	/// <exception cref="WebViewerCertificateException">大きすぎる場合</exception>
	private static void EnsureFileSize(string path) {
		if (new FileInfo(path).Length > MaxFileSize) {
			throw new WebViewerCertificateException(WebViewerCertificateError.FileTooLarge);
		}
	}
}