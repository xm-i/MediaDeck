using System.Net;
using System.Net.Sockets;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces;
using MediaDeck.Composition.Objects;
using MediaDeck.Composition.Stores.Config.Model;
using MediaDeck.ViewModels.Tools;
using MediaDeck.WebViewer.Services;
using Moq;
using Shouldly;

namespace MediaDeck.Core.Tests.WebViewer;

/// <summary>
/// Web ビューアの接続情報（URL・QR コード・ドメイン名）の作成を検証するテスト。
/// </summary>
public sealed class WebViewerAccessInfoTests {
	/// <summary>
	/// PIN が必須の場合は QR コードの URL にだけアクセストークンを含め、URL 一覧には含めないことを検証します。
	/// </summary>
	[Fact]
	public void CreateAccessInfo_PinRequired_EmbedsTokenOnlyInQrCodeUrl() {
		var info = WebViewerService.CreateAccessInfo(5288, null, ["192.168.1.20", "10.0.0.5"], string.Empty, true, "tok-en_1", "012345");

		info.Port.ShouldBe(5288);
		info.UseHttps.ShouldBeFalse();
		info.BaseUrls.ShouldBe(["http://192.168.1.20:5288/", "http://10.0.0.5:5288/"]);
		info.QrCodeHost.ShouldBe("192.168.1.20");
		info.QrCodeUrl.ShouldBe("http://192.168.1.20:5288/?token=tok-en_1");
		info.QrCodePng.ShouldNotBeNull();
		// PNG のシグネチャ
		info.QrCodePng![..4].ShouldBe(new byte[] { 0x89, 0x50, 0x4E, 0x47 });
		info.IsPinRequired.ShouldBeTrue();
		info.Pin.ShouldBe("012345");
		info.IsQrCodeHostCoveredByCertificate.ShouldBeTrue();
	}

	/// <summary>
	/// PIN が不要な場合は QR コードにアクセストークンを含めないことを検証します。
	/// </summary>
	[Fact]
	public void CreateAccessInfo_PinNotRequired_QrCodeHasPlainUrl() {
		var info = WebViewerService.CreateAccessInfo(5288, null, ["192.168.1.20"], string.Empty, false, "token", "012345");

		info.QrCodeUrl.ShouldBe("http://192.168.1.20:5288/");
		info.IsPinRequired.ShouldBeFalse();
	}

	/// <summary>
	/// 標準のポート番号（HTTP は 80、HTTPS は 443）の場合は URL にポート番号を書かず、それ以外は書くことを検証します。
	/// </summary>
	[Fact]
	public void CreateAccessInfo_DefaultPort_OmitsPortFromUrl() {
		var certificate = CreateCertificateInfo(["mediadeck.home"], []);

		WebViewerService.CreateAccessInfo(80, null, ["mediadeck.home"], string.Empty, false, "token", "000000").QrCodeUrl.ShouldBe("http://mediadeck.home/");
		WebViewerService.CreateAccessInfo(443, certificate, ["mediadeck.home"], string.Empty, false, "token", "000000").QrCodeUrl.ShouldBe("https://mediadeck.home/");
		WebViewerService.CreateAccessInfo(443, null, ["mediadeck.home"], string.Empty, true, "abc", "000000").QrCodeUrl.ShouldBe("http://mediadeck.home:443/?token=abc");
		WebViewerService.CreateAccessInfo(80, certificate, ["mediadeck.home"], string.Empty, false, "token", "000000").BaseUrls.ShouldBe(["https://mediadeck.home:80/"]);
	}

	/// <summary>
	/// ポート番号は HTTP・HTTPS の標準のポート番号と 1024～65535 だけを設定できることを検証します。
	/// </summary>
	/// <param name="port">ポート番号</param>
	/// <param name="expected">設定できる場合は true</param>
	[Theory]
	[InlineData(80, true)]
	[InlineData(443, true)]
	[InlineData(1024, true)]
	[InlineData(65535, true)]
	[InlineData(0, false)]
	[InlineData(79, false)]
	[InlineData(81, false)]
	[InlineData(442, false)]
	[InlineData(444, false)]
	[InlineData(1023, false)]
	[InlineData(65536, false)]
	public void IsValidPort_AllowsDefaultPortsAndUnprivilegedRange(int port, bool expected) {
		WebViewerConfigModel.IsValidPort(port).ShouldBe(expected);
	}

	/// <summary>
	/// 設定したホストが候補にあれば QR コードに使い、なければ先頭のホストを使うことを検証します。
	/// </summary>
	[Fact]
	public void CreateAccessInfo_UsesPreferredQrCodeHostWhenAvailable() {
		string[] hosts = ["192.168.1.20", "10.0.0.5"];

		WebViewerService.CreateAccessInfo(5288, null, hosts, "10.0.0.5", false, "token", "000000").QrCodeUrl.ShouldBe("http://10.0.0.5:5288/");
		WebViewerService.CreateAccessInfo(5288, null, hosts, "172.16.0.9", false, "token", "000000").QrCodeHost.ShouldBe("192.168.1.20");
	}

	/// <summary>
	/// HTTPS の場合は https の URL にし、QR コードのホストが証明書の対象かどうかを判定することを検証します。
	/// </summary>
	[Fact]
	public void CreateAccessInfo_Https_UsesHttpsAndChecksCertificateCoverage() {
		var certificate = CreateCertificateInfo(["mediadeck.home"], ["192.168.1.20"]);

		var covered = WebViewerService.CreateAccessInfo(5288, certificate, ["mediadeck.home", "192.168.1.20", "10.0.0.5"], string.Empty, false, "token", "000000");
		covered.UseHttps.ShouldBeTrue();
		covered.BaseUrls[0].ShouldBe("https://mediadeck.home:5288/");
		covered.IsQrCodeHostCoveredByCertificate.ShouldBeTrue();

		var notCovered = WebViewerService.CreateAccessInfo(5288, certificate, ["mediadeck.home", "192.168.1.20", "10.0.0.5"], "10.0.0.5", false, "token", "000000");
		notCovered.IsQrCodeHostCoveredByCertificate.ShouldBeFalse();
	}

	/// <summary>
	/// ホストがない場合は QR コードを作らないことを検証します。
	/// </summary>
	[Fact]
	public void CreateAccessInfo_NoHosts_HasNoQrCode() {
		var info = WebViewerService.CreateAccessInfo(5288, null, [], string.Empty, true, "token", "012345");

		info.BaseUrls.ShouldBeEmpty();
		info.QrCodeHost.ShouldBeNull();
		info.QrCodeUrl.ShouldBeNull();
		info.QrCodePng.ShouldBeNull();
	}

	/// <summary>
	/// 設定したドメイン名を先頭にし、正しくないドメイン名は使わないことを検証します。
	/// </summary>
	[Fact]
	public void CreateHosts_PutsHostNameFirstAndSkipsInvalid() {
		IPAddress[] addresses = [IPAddress.Parse("192.168.1.20"), IPAddress.Parse("10.0.0.5")];

		WebViewerService.CreateHosts(" MediaDeck.Home. ", addresses).ShouldBe(["mediadeck.home", "192.168.1.20", "10.0.0.5"]);
		WebViewerService.CreateHosts("http://bad host", addresses).ShouldBe(["192.168.1.20", "10.0.0.5"]);
		WebViewerService.CreateHosts("192.168.1.20", addresses).ShouldBe(["192.168.1.20", "10.0.0.5"]);
	}

	/// <summary>
	/// ドメイン名の入力を検証し、比較しやすい形にそろえることを検証します。
	/// </summary>
	/// <param name="input">入力値</param>
	/// <param name="isValid">正しい入力かどうか</param>
	/// <param name="expected">そろえた値</param>
	[Theory]
	[InlineData("", true, "")]
	[InlineData("  ", true, "")]
	[InlineData("MediaDeck.Home", true, "mediadeck.home")]
	[InlineData("nas.local.", true, "nas.local")]
	[InlineData("192.168.1.5", true, "192.168.1.5")]
	[InlineData("http://mediadeck.home", false, "")]
	[InlineData("mediadeck.home:5288", false, "")]
	[InlineData("bad host", false, "")]
	[InlineData("fe80::1", false, "")]
	public void TryNormalizeHostName_ValidatesInput(string input, bool isValid, string expected) {
		WebViewerConfigModel.TryNormalizeHostName(input, out var hostName).ShouldBe(isValid);
		hostName.ShouldBe(expected);
	}

	/// <summary>
	/// コピーする URL は QR コードのホストのものになることを検証します。
	/// </summary>
	[Fact]
	public void GetQrCodeHostUrl_ReturnsUrlOfQrCodeHost() {
		var info = WebViewerService.CreateAccessInfo(5288, null, ["192.168.1.20", "10.0.0.5"], "10.0.0.5", false, "token", "000000");

		WebViewerWindowViewModel.GetQrCodeHostUrl(info).ShouldBe("http://10.0.0.5:5288/");
		WebViewerWindowViewModel.GetQrCodeHostUrl(null).ShouldBeNull();
	}

	/// <summary>
	/// 名前解決の結果がこの PC の LAN 内の IP アドレスを含む場合は一致、含まない場合は不一致とすることを検証します。
	/// </summary>
	[Fact]
	public async Task CheckHostNameAsync_ComparesResolvedAddressesWithLan() {
		IReadOnlyList<IPAddress> lan = [IPAddress.Parse("192.168.1.20"), IPAddress.Parse("10.0.0.5")];
		string? requested = null;

		var matched = await WebViewerService.CheckHostNameAsync(
			" MediaDeck.Home. ",
			(host, _) => {
				requested = host;
				return Task.FromResult(new[] { IPAddress.Parse("192.168.1.50"), IPAddress.Parse("10.0.0.5") });
			},
			() => lan,
			TimeSpan.FromSeconds(5),
			CancellationToken.None);
		requested.ShouldBe("mediadeck.home");
		matched.Status.ShouldBe(WebViewerHostNameCheckStatus.Matched);

		var mismatched = await WebViewerService.CheckHostNameAsync(
			"proxy.home",
			(_, _) => Task.FromResult(new[] { IPAddress.Parse("192.168.1.50"), IPAddress.Parse("192.168.1.50"), IPAddress.IPv6Loopback }),
			() => lan,
			TimeSpan.FromSeconds(5),
			CancellationToken.None);
		mismatched.Status.ShouldBe(WebViewerHostNameCheckStatus.Mismatched);
		mismatched.ResolvedAddresses.ShouldBe(["192.168.1.50"]);
	}

	/// <summary>
	/// 名前解決できない場合（IPv4 アドレスがない、エラー、時間切れ）は名前解決できなかったとすることを検証します。
	/// </summary>
	[Fact]
	public async Task CheckHostNameAsync_UnresolvedCases_ReturnNotResolved() {
		IReadOnlyList<IPAddress> lan = [IPAddress.Parse("192.168.1.20")];
		Func<string, CancellationToken, Task<IPAddress[]>>[] resolvers = [
			(_, _) => Task.FromResult(new[] { IPAddress.IPv6Loopback }),
			(_, _) => Task.FromException<IPAddress[]>(new SocketException((int)SocketError.HostNotFound)),
			// キャンセルに応じない名前解決でも、時間切れで打ち切る
			(_, _) => new TaskCompletionSource<IPAddress[]>().Task,
		];

		foreach (var resolve in resolvers) {
			var result = await WebViewerService.CheckHostNameAsync("mediadeck.home", resolve, () => lan, TimeSpan.FromMilliseconds(100), CancellationToken.None);
			result.Status.ShouldBe(WebViewerHostNameCheckStatus.NotResolved);
			result.ResolvedAddresses.ShouldBeEmpty();
		}
	}

	/// <summary>
	/// ドメイン名が空や正しくない場合は確認せず、IP アドレスの場合は名前解決せずに比べることを検証します。
	/// </summary>
	[Fact]
	public async Task CheckHostNameAsync_EmptyOrAddress_SkipsResolve() {
		IReadOnlyList<IPAddress> lan = [IPAddress.Parse("192.168.1.20")];
		Func<string, CancellationToken, Task<IPAddress[]>> resolve = (_, _) => throw new InvalidOperationException("名前解決は呼ばれない想定");

		(await WebViewerService.CheckHostNameAsync(string.Empty, resolve, () => lan, TimeSpan.FromSeconds(5), CancellationToken.None))
			.Status.ShouldBe(WebViewerHostNameCheckStatus.NotChecked);
		(await WebViewerService.CheckHostNameAsync("http://bad", resolve, () => lan, TimeSpan.FromSeconds(5), CancellationToken.None))
			.Status.ShouldBe(WebViewerHostNameCheckStatus.NotChecked);
		(await WebViewerService.CheckHostNameAsync("192.168.1.20", resolve, () => lan, TimeSpan.FromSeconds(5), CancellationToken.None))
			.Status.ShouldBe(WebViewerHostNameCheckStatus.Matched);
		(await WebViewerService.CheckHostNameAsync("192.168.1.99", resolve, () => lan, TimeSpan.FromSeconds(5), CancellationToken.None))
			.Status.ShouldBe(WebViewerHostNameCheckStatus.Mismatched);
	}

	/// <summary>
	/// 呼び出し元がキャンセルした場合は、結果を返さずにキャンセルを伝えることを検証します。
	/// </summary>
	[Fact]
	public async Task CheckHostNameAsync_CallerCancellation_Throws() {
		using var cancellation = new CancellationTokenSource();
		await cancellation.CancelAsync();

		await Should.ThrowAsync<OperationCanceledException>(() => WebViewerService.CheckHostNameAsync(
			"mediadeck.home",
			(_, ct) => Task.FromCanceled<IPAddress[]>(ct),
			() => [],
			TimeSpan.FromSeconds(5),
			cancellation.Token));
	}

	/// <summary>
	/// 確認の結果に応じた注意の文言を作ることを検証します。
	/// </summary>
	[Fact]
	public void CreateHostNameWarning_ReturnsMessageForProblemsOnly() {
		var stringProvider = new Mock<IStringProvider>();
		stringProvider.Setup(x => x.GetString("WebViewerWindow_HostNameNotResolved")).Returns("not-resolved");
		stringProvider.Setup(x => x.GetString("WebViewerWindow_HostNameMismatch", It.IsAny<object?[]>()))
			.Returns<string, object?[]>((_, args) => $"mismatch:{args[0]}");

		WebViewerWindowViewModel.CreateHostNameWarning(new WebViewerHostNameCheckResult(WebViewerHostNameCheckStatus.Matched, ["192.168.1.20"]), stringProvider.Object).ShouldBeEmpty();
		WebViewerWindowViewModel.CreateHostNameWarning(new WebViewerHostNameCheckResult(WebViewerHostNameCheckStatus.NotChecked, []), stringProvider.Object).ShouldBeEmpty();
		WebViewerWindowViewModel.CreateHostNameWarning(new WebViewerHostNameCheckResult(WebViewerHostNameCheckStatus.NotResolved, []), stringProvider.Object).ShouldBe("not-resolved");
		WebViewerWindowViewModel.CreateHostNameWarning(new WebViewerHostNameCheckResult(WebViewerHostNameCheckStatus.Mismatched, ["192.168.1.50", "192.168.1.51"]), stringProvider.Object)
			.ShouldBe("mismatch:192.168.1.50, 192.168.1.51");
	}

	/// <summary>
	/// ドメイン名がこの PC を指していることを確認できた場合だけ、確認できた旨の文言を作ることを検証します。
	/// </summary>
	[Fact]
	public void CreateHostNameVerifiedMessage_ReturnsMessageOnlyWhenMatched() {
		var stringProvider = new Mock<IStringProvider>();
		stringProvider.Setup(x => x.GetString("WebViewerWindow_HostNameVerified", It.IsAny<object?[]>()))
			.Returns<string, object?[]>((_, args) => $"verified:{args[0]}");

		WebViewerWindowViewModel.CreateHostNameVerifiedMessage(new WebViewerHostNameCheckResult(WebViewerHostNameCheckStatus.Matched, ["192.168.1.20", "10.0.0.5"]), stringProvider.Object)
			.ShouldBe("verified:192.168.1.20, 10.0.0.5");
		WebViewerWindowViewModel.CreateHostNameVerifiedMessage(new WebViewerHostNameCheckResult(WebViewerHostNameCheckStatus.Mismatched, ["192.168.1.50"]), stringProvider.Object).ShouldBeEmpty();
		WebViewerWindowViewModel.CreateHostNameVerifiedMessage(new WebViewerHostNameCheckResult(WebViewerHostNameCheckStatus.NotResolved, []), stringProvider.Object).ShouldBeEmpty();
		WebViewerWindowViewModel.CreateHostNameVerifiedMessage(new WebViewerHostNameCheckResult(WebViewerHostNameCheckStatus.NotChecked, []), stringProvider.Object).ShouldBeEmpty();
	}

	/// <summary>
	/// テスト用の証明書の情報を作成します。
	/// </summary>
	/// <param name="dnsNames">対象のドメイン名</param>
	/// <param name="ipAddresses">対象の IP アドレス</param>
	/// <returns>証明書の情報</returns>
	internal static WebViewerCertificateInfo CreateCertificateInfo(string[] dnsNames, string[] ipAddresses) {
		return new WebViewerCertificateInfo("AB", "CN=test", dnsNames, ipAddresses, DateTimeOffset.UnixEpoch, DateTimeOffset.MaxValue, true);
	}

	/// <summary>
	/// 受け付ける Host の名前に、設定したドメイン名・PC 名・<c>PC 名.local</c>・localhost と、Windows の設定で付けた PC 名（15 文字を超えて NetBIOS 名と異なる場合）が入ることを検証します。
	/// </summary>
	[Fact]
	public void CreateAllowedHostNames_IncludesConfiguredNameMachineNameAndWindowsHostName() {
		WebViewerService.CreateAllowedHostNames("mediadeck.home", "MY-PC", "my-long-pc-name")
			.ShouldBe(["mediadeck.home", "my-pc", "my-pc.local", "localhost", "my-long-pc-name", "my-long-pc-name.local"]);
		WebViewerService.CreateAllowedHostNames(string.Empty, "MY-PC", null)
			.ShouldBe(["my-pc", "my-pc.local", "localhost"]);
		// 設定で付けた PC 名が NetBIOS 名と同じ場合は重複させない
		WebViewerService.CreateAllowedHostNames(string.Empty, "MY-PC", "my-pc")
			.ShouldBe(["my-pc", "my-pc.local", "localhost"]);
	}
}