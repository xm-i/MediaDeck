using MediaDeck.WebViewer.Security;
using Shouldly;

namespace MediaDeck.Core.Tests.WebViewer;

/// <summary>
/// <see cref="WebViewerAccessControl"/> の単体テスト。
/// </summary>
public sealed class WebViewerAccessControlTests {
	/// <summary>
	/// PIN は 6 桁の数字で、アクセストークンは URL にそのまま含められる十分な長さの文字列であることを検証します。
	/// </summary>
	[Fact]
	public void Constructor_GeneratesSixDigitPinAndUrlSafeToken() {
		var sut = new WebViewerAccessControl();

		sut.Pin.Length.ShouldBe(WebViewerAccessControl.PinLength);
		sut.Pin.ShouldAllBe(x => char.IsAsciiDigit(x));
		sut.AccessToken.Length.ShouldBeGreaterThanOrEqualTo(40);
		sut.AccessToken.ShouldAllBe(x => char.IsAsciiLetterOrDigit(x) || x == '-' || x == '_');
	}

	/// <summary>
	/// 設定が反映されるまでは、安全側として PIN を必須にしていることを検証します。
	/// </summary>
	[Fact]
	public void Constructor_RequiresPinByDefault() {
		var sut = new WebViewerAccessControl();

		sut.IsPinRequired.ShouldBeTrue();
		sut.IsPinRequired = false;
		sut.IsPinRequired.ShouldBeFalse();
	}

	/// <summary>
	/// 正しいアクセストークンではセッションが発行され、誤ったものでは発行されないことを検証します。
	/// </summary>
	[Fact]
	public void TryCreateSessionWithToken_IssuesSessionOnlyForCorrectToken() {
		var sut = new WebViewerAccessControl();

		sut.TryCreateSessionWithToken("wrong", out var rejected).ShouldBeFalse();
		rejected.ShouldBeNull();
		sut.TryCreateSessionWithToken(null, out _).ShouldBeFalse();

		sut.TryCreateSessionWithToken(sut.AccessToken, out var sessionId).ShouldBeTrue();
		sut.IsValidSession(sessionId).ShouldBeTrue();
		sut.IsValidSession("unknown").ShouldBeFalse();
		sut.IsValidSession(null).ShouldBeFalse();
	}

	/// <summary>
	/// 正しい PIN（前後の空白は無視）でセッションが発行されることを検証します。
	/// </summary>
	[Fact]
	public void VerifyPin_CorrectPin_IssuesSession() {
		var sut = new WebViewerAccessControl();

		var result = sut.VerifyPin($" {sut.Pin} ");

		result.Status.ShouldBe(PinVerificationStatus.Success);
		sut.IsValidSession(result.SessionId).ShouldBeTrue();
	}

	/// <summary>
	/// 失敗が上限に達すると、正しい PIN でも一定時間受け付けず、時間が過ぎれば受け付けることを検証します。
	/// </summary>
	[Fact]
	public void VerifyPin_TooManyFailures_LocksOutUntilDurationElapses() {
		var time = new ManualTimeProvider();
		var sut = new WebViewerAccessControl(time);
		var wrongPin = sut.Pin == "000000" ? "111111" : "000000";

		for (var i = 0; i < WebViewerAccessControl.MaxFailedAttempts; i++) {
			sut.VerifyPin(wrongPin).Status.ShouldBe(PinVerificationStatus.Invalid);
		}

		var locked = sut.VerifyPin(sut.Pin);
		locked.Status.ShouldBe(PinVerificationStatus.LockedOut);
		locked.RetryAfter.ShouldBe(WebViewerAccessControl.LockoutDuration);

		time.Now += WebViewerAccessControl.LockoutDuration;
		sut.VerifyPin(sut.Pin).Status.ShouldBe(PinVerificationStatus.Success);
	}

	/// <summary>
	/// 成功すると失敗回数が数え直しになることを検証します。
	/// </summary>
	[Fact]
	public void VerifyPin_SuccessResetsFailureCount() {
		var sut = new WebViewerAccessControl(new ManualTimeProvider());
		var wrongPin = sut.Pin == "000000" ? "111111" : "000000";

		for (var i = 0; i < WebViewerAccessControl.MaxFailedAttempts - 1; i++) {
			sut.VerifyPin(wrongPin);
		}
		sut.VerifyPin(sut.Pin).Status.ShouldBe(PinVerificationStatus.Success);

		sut.VerifyPin(wrongPin).Status.ShouldBe(PinVerificationStatus.Invalid);
	}

	/// <summary>
	/// 再発行すると、以前のトークン・PIN・セッション・署名がすべて無効になることを検証します。
	/// </summary>
	[Fact]
	public void Regenerate_InvalidatesPreviousCredentialsAndSessions() {
		var sut = new WebViewerAccessControl();
		var oldToken = sut.AccessToken;
		sut.TryCreateSessionWithToken(oldToken, out var sessionId).ShouldBeTrue();
		var oldSignature = sut.CreateItemSignature(42);

		sut.Regenerate();

		sut.AccessToken.ShouldNotBe(oldToken);
		sut.IsValidSession(sessionId).ShouldBeFalse();
		sut.TryCreateSessionWithToken(oldToken, out _).ShouldBeFalse();
		sut.IsValidItemSignature(42, oldSignature).ShouldBeFalse();
	}

	/// <summary>
	/// セッション数が上限を超えると、古いものから破棄されることを検証します。
	/// </summary>
	[Fact]
	public void CreateSession_OverLimit_EvictsOldest() {
		var sut = new WebViewerAccessControl();
		var sessions = new List<string>();
		for (var i = 0; i < WebViewerAccessControl.MaxSessions + 1; i++) {
			sut.TryCreateSessionWithToken(sut.AccessToken, out var sessionId).ShouldBeTrue();
			sessions.Add(sessionId!);
		}

		sut.IsValidSession(sessions[0]).ShouldBeFalse();
		sut.IsValidSession(sessions[1]).ShouldBeTrue();
		sut.IsValidSession(sessions[^1]).ShouldBeTrue();
	}

	/// <summary>
	/// ファイルごとの署名は、そのファイルにだけ有効であることを検証します。
	/// </summary>
	[Fact]
	public void ItemSignature_IsValidOnlyForSameItem() {
		var sut = new WebViewerAccessControl();
		var signature = sut.CreateItemSignature(10);

		sut.IsValidItemSignature(10, signature).ShouldBeTrue();
		sut.IsValidItemSignature(11, signature).ShouldBeFalse();
		sut.IsValidItemSignature(10, null).ShouldBeFalse();
		sut.IsValidItemSignature(10, "!!not-base64!!").ShouldBeFalse();
		sut.IsValidItemSignature(10, signature[..^2]).ShouldBeFalse();
	}

	/// <summary>
	/// IP アドレスの Host と localhost は常に受け付け、名前は設定したものだけを大文字小文字と末尾のドットを無視して受け付けることを検証します。
	/// </summary>
	[Fact]
	public void IsAllowedHost_AcceptsIpAddressesAndConfiguredNamesOnly() {
		var sut = new WebViewerAccessControl();

		sut.IsAllowedHost("192.168.1.10").ShouldBeTrue();
		sut.IsAllowedHost("[fe80::1]").ShouldBeTrue();
		sut.IsAllowedHost("::1").ShouldBeTrue();
		sut.IsAllowedHost("localhost").ShouldBeTrue();
		sut.IsAllowedHost("attacker.example").ShouldBeFalse();
		sut.IsAllowedHost("mypc").ShouldBeFalse();
		sut.IsAllowedHost("").ShouldBeFalse();
		sut.IsAllowedHost(null).ShouldBeFalse();

		sut.SetAllowedHostNames(["mypc", "mypc.local", " media.home. ", ""]);

		sut.IsAllowedHost("MyPC").ShouldBeTrue();
		sut.IsAllowedHost("mypc.local.").ShouldBeTrue();
		sut.IsAllowedHost("media.home").ShouldBeTrue();
		sut.IsAllowedHost("localhost").ShouldBeTrue();
		sut.IsAllowedHost("mypc.attacker.example").ShouldBeFalse();

		// 設定を変えると、前の名前は受け付けなくなる
		sut.SetAllowedHostNames(["otherpc"]);
		sut.IsAllowedHost("mypc").ShouldBeFalse();
		sut.IsAllowedHost("otherpc").ShouldBeTrue();
	}
}
