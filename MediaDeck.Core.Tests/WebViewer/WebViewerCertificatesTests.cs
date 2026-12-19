using System.Net;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using MediaDeck.WebViewer.Security;
using Shouldly;

namespace MediaDeck.Core.Tests.WebViewer;

/// <summary>
/// <see cref="WebViewerCertificates"/> の証明書の作成・読み込み・判定を検証するテスト。
/// </summary>
public sealed class WebViewerCertificatesTests : IDisposable {
	private readonly string _tempDirectory = Path.Combine(Path.GetTempPath(), $"MediaDeckCertificateTest_{Guid.NewGuid():N}");

	/// <summary>
	/// <see cref="WebViewerCertificatesTests"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	public WebViewerCertificatesTests() {
		Directory.CreateDirectory(this._tempDirectory);
	}

	/// <inheritdoc />
	public void Dispose() {
		try {
			Directory.Delete(this._tempDirectory, true);
		} catch (IOException) {
			// 後片付けの失敗はテスト結果に影響させない
		}
	}

	/// <summary>
	/// 自己署名証明書に、指定したドメイン名・IP アドレス・サーバー認証用途・有効期間が設定されることを検証します。
	/// </summary>
	[Fact]
	public void CreateSelfSigned_SetsNamesUsageAndValidity() {
		var now = new DateTimeOffset(2026, 12, 1, 0, 0, 0, TimeSpan.Zero);

		using var certificate = WebViewerCertificates.CreateSelfSigned(["mediadeck.home", "bad name", "pc"], [IPAddress.Parse("192.168.1.20")], now);
		var info = WebViewerCertificates.GetInfo(certificate);

		certificate.HasPrivateKey.ShouldBeTrue();
		info.DnsNames.ShouldBe(["mediadeck.home", "pc"]);
		info.IpAddresses.ShouldBe(["192.168.1.20"]);
		info.IsSelfSigned.ShouldBeTrue();
		info.Subject.ShouldContain("CN=mediadeck.home");
		info.NotBefore.ShouldBe(now.AddDays(-1));
		info.NotAfter.ShouldBe(now.AddDays(WebViewerCertificates.SelfSignedValidityDays));
		var usage = certificate.Extensions.OfType<X509EnhancedKeyUsageExtension>().Single();
		usage.EnhancedKeyUsages.Cast<Oid>().Select(x => x.Value).ShouldContain("1.3.6.1.5.5.7.3.1");
		certificate.Extensions.OfType<X509BasicConstraintsExtension>().Single().CertificateAuthority.ShouldBeFalse();
	}

	/// <summary>
	/// パスワード付きの PFX を読み込め、パスワードが違う場合は失敗することを検証します。
	/// </summary>
	[Fact]
	public void LoadFromFile_Pfx_RequiresCorrectPassword() {
		using var source = CreateCertificate();
		var path = Path.Combine(this._tempDirectory, "server.pfx");
		File.WriteAllBytes(path, source.Export(X509ContentType.Pkcs12, "secret"));

		using var loaded = WebViewerCertificates.LoadFromFile(path, null, "secret");
		loaded.Thumbprint.ShouldBe(source.Thumbprint);
		loaded.HasPrivateKey.ShouldBeTrue();

		Should.Throw<WebViewerCertificateException>(() => WebViewerCertificates.LoadFromFile(path, null, "wrong"))
			.Error.ShouldBe(WebViewerCertificateError.InvalidFileOrPassword);
	}

	/// <summary>
	/// 証明書と秘密鍵が 1 つの PEM ファイルにある場合と、別々のファイルにある場合の両方を読み込めることを検証します。
	/// </summary>
	[Fact]
	public void LoadFromFile_Pem_CombinedAndSeparateKey() {
		using var source = CreateCertificate();
		var certificatePem = source.ExportCertificatePem();
		var keyPem = source.GetRSAPrivateKey()!.ExportPkcs8PrivateKeyPem();
		var combinedPath = this.Write("combined.pem", certificatePem + "\n" + keyPem);
		var certificatePath = this.Write("server.crt", certificatePem);
		var keyPath = this.Write("server.key", keyPem);

		using var combined = WebViewerCertificates.LoadFromFile(combinedPath, null, null);
		using var separate = WebViewerCertificates.LoadFromFile(certificatePath, keyPath, null);

		combined.Thumbprint.ShouldBe(source.Thumbprint);
		combined.HasPrivateKey.ShouldBeTrue();
		separate.Thumbprint.ShouldBe(source.Thumbprint);
		separate.HasPrivateKey.ShouldBeTrue();
	}

	/// <summary>
	/// 暗号化された秘密鍵は、パスワードがなければ失敗し、あれば読み込めることを検証します。
	/// </summary>
	[Fact]
	public void LoadFromFile_EncryptedPem_RequiresPassword() {
		using var source = CreateCertificate();
		var certificatePath = this.Write("server.crt", source.ExportCertificatePem());
		var parameters = new PbeParameters(PbeEncryptionAlgorithm.Aes256Cbc, HashAlgorithmName.SHA256, 1000);
		var keyPath = this.Write("server.key", source.GetRSAPrivateKey()!.ExportEncryptedPkcs8PrivateKeyPem("secret", parameters));

		Should.Throw<WebViewerCertificateException>(() => WebViewerCertificates.LoadFromFile(certificatePath, keyPath, null))
			.Error.ShouldBe(WebViewerCertificateError.PasswordRequired);
		using var loaded = WebViewerCertificates.LoadFromFile(certificatePath, keyPath, "secret");
		loaded.HasPrivateKey.ShouldBeTrue();
	}

	/// <summary>
	/// 秘密鍵のない PEM は使えないことを検証します。
	/// </summary>
	[Fact]
	public void LoadFromFile_PemWithoutKey_Fails() {
		using var source = CreateCertificate();
		var certificatePath = this.Write("server.crt", source.ExportCertificatePem());

		WebViewerCertificates.PemContainsPrivateKey(certificatePath).ShouldBeFalse();
		Should.Throw<WebViewerCertificateException>(() => WebViewerCertificates.LoadFromFile(certificatePath, null, null))
			.Error.ShouldBe(WebViewerCertificateError.NoPrivateKey);
	}

	/// <summary>
	/// 大きすぎるファイルは読み込まないことを検証します。
	/// </summary>
	[Fact]
	public void LoadFromFile_TooLarge_Fails() {
		var path = Path.Combine(this._tempDirectory, "large.pem");
		File.WriteAllBytes(path, new byte[WebViewerCertificates.MaxFileSize + 1]);

		Should.Throw<WebViewerCertificateException>(() => WebViewerCertificates.LoadFromFile(path, null, null))
			.Error.ShouldBe(WebViewerCertificateError.FileTooLarge);
	}

	/// <summary>
	/// 拡張子で PFX / PKCS#12 のファイルを判定することを検証します。
	/// </summary>
	/// <param name="path">ファイルのパス</param>
	/// <param name="expected">PFX / PKCS#12 の場合は true</param>
	[Theory]
	[InlineData("a.pfx", true)]
	[InlineData("a.P12", true)]
	[InlineData("a.pem", false)]
	[InlineData("a.crt", false)]
	public void IsPkcs12File_ChecksExtension(string path, bool expected) {
		WebViewerCertificates.IsPkcs12File(path).ShouldBe(expected);
	}

	/// <summary>
	/// 証明書の対象の判定で、IP アドレス・大文字小文字・ワイルドカードを扱えることを検証します。
	/// </summary>
	/// <param name="host">ホスト</param>
	/// <param name="expected">対象に含まれる場合は true</param>
	[Theory]
	[InlineData("mediadeck.home", true)]
	[InlineData("MediaDeck.Home", true)]
	[InlineData("photos.example.com", true)]
	[InlineData("a.photos.example.com", false)]
	[InlineData("example.com", false)]
	[InlineData("192.168.1.20", true)]
	[InlineData("192.168.1.21", false)]
	public void Covers_MatchesHosts(string host, bool expected) {
		var certificate = WebViewerAccessInfoTests.CreateCertificateInfo(["mediadeck.home", "*.example.com"], ["192.168.1.20"]);

		WebViewerCertificates.Covers(certificate, host).ShouldBe(expected);
	}

	/// <summary>
	/// 自己署名証明書の対象のドメイン名と IP アドレスを、設定と PC の名前から作ることを検証します。
	/// </summary>
	[Fact]
	public void CreateNames_IncludesHostNameMachineNameAndLoopback() {
		WebViewerCertificates.CreateDnsNames("mediadeck.home", "MY-PC").ShouldBe(["mediadeck.home", "my-pc", "my-pc.local", "localhost"]);
		WebViewerCertificates.CreateDnsNames(string.Empty, "MY-PC").ShouldBe(["my-pc", "my-pc.local", "localhost"]);

		var addresses = WebViewerCertificates.CreateIpAddresses("192.168.1.5", [IPAddress.Parse("192.168.1.20"), IPAddress.Parse("192.168.1.5")]);
		addresses.ShouldBe([IPAddress.Parse("192.168.1.5"), IPAddress.Parse("192.168.1.20"), IPAddress.Loopback]);
	}

	/// <summary>
	/// テスト用の自己署名証明書を作成します。
	/// </summary>
	/// <returns>秘密鍵付きの証明書</returns>
	internal static X509Certificate2 CreateCertificate() {
		return WebViewerCertificates.CreateSelfSigned(["localhost"], [IPAddress.Loopback], DateTimeOffset.UtcNow);
	}

	/// <summary>
	/// 一時フォルダーにテキストファイルを書き込みます。
	/// </summary>
	/// <param name="name">ファイル名</param>
	/// <param name="content">内容</param>
	/// <returns>書き込んだファイルのパス</returns>
	private string Write(string name, string content) {
		var path = Path.Combine(this._tempDirectory, name);
		File.WriteAllText(path, content);
		return path;
	}
}