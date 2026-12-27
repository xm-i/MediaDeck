using MediaDeck.WebViewer.Security;
using Microsoft.Extensions.Logging.Abstractions;
using Shouldly;

namespace MediaDeck.Core.Tests.WebViewer;

/// <summary>
/// <see cref="WebViewerSessionStore"/> と、<see cref="WebViewerAccessControl"/> によるログインの保持の単体テスト。
/// </summary>
public sealed class WebViewerSessionStoreTests : IDisposable {
	private readonly string _directory = Path.Combine(Path.GetTempPath(), $"MediaDeckWebViewerSessions_{Guid.NewGuid():N}");
	private readonly ManualTimeProvider _timeProvider = new();

	/// <summary>
	/// 保存先のファイルのパス
	/// </summary>
	private string FilePath {
		get {
			return Path.Combine(this._directory, WebViewerSessionStore.FileName);
		}
	}

	/// <inheritdoc />
	public void Dispose() {
		if (Directory.Exists(this._directory)) {
			TestFiles.DeleteDirectory(this._directory);
		}
	}

	/// <summary>
	/// 起動し直してもログインと端末の名前を保ち、ファイルにはセッション ID そのものを書かないことを検証します。
	/// </summary>
	[Fact]
	public void Session_SurvivesRestartWithoutStoringRawId() {
		var sessionId = Login(this.CreateAccessControl(), "iPhone · Safari");
		File.ReadAllText(this.FilePath).ShouldNotContain(sessionId);

		var restarted = this.CreateAccessControl();

		var session = restarted.GetSessions().ShouldHaveSingleItem();
		session.DeviceName.ShouldBe("iPhone · Safari");
		restarted.UseSession(sessionId, string.Empty).ShouldBe(session.Key);
		// ファイルに書いたハッシュを知っていても、ログインには使えない
		restarted.IsValidSession(session.Key).ShouldBeFalse();
	}

	/// <summary>
	/// 最後に使ってから期限を過ぎるとログインが切れ、使い続けている間は切れないことを検証します。
	/// </summary>
	[Fact]
	public void Session_ExpiresAfterLastUse() {
		var accessControl = this.CreateAccessControl();
		var sessionId = Login(accessControl, "a");

		this._timeProvider.Now += WebViewerAccessControl.SessionLifetime - TimeSpan.FromHours(1);
		accessControl.UseSession(sessionId, "a").ShouldNotBeNull();
		this._timeProvider.Now += WebViewerAccessControl.SessionLifetime - TimeSpan.FromHours(1);
		var restarted = this.CreateAccessControl();
		restarted.IsValidSession(sessionId).ShouldBeTrue();

		this._timeProvider.Now += TimeSpan.FromHours(2);
		restarted.IsValidSession(sessionId).ShouldBeFalse();
		this.CreateAccessControl().GetSessions().ShouldBeEmpty();
	}

	/// <summary>
	/// 端末の切断と再発行が、ファイルにも反映されることを検証します。
	/// </summary>
	[Fact]
	public void RemoveAndRegenerate_AreSaved() {
		var accessControl = this.CreateAccessControl();
		var first = Login(accessControl, "a");
		var second = Login(accessControl, "b");

		accessControl.RemoveSession(accessControl.UseSession(first, "a").ShouldNotBeNull());
		var restarted = this.CreateAccessControl();
		restarted.IsValidSession(first).ShouldBeFalse();
		restarted.IsValidSession(second).ShouldBeTrue();

		restarted.Regenerate();
		this.CreateAccessControl().GetSessions().ShouldBeEmpty();
	}

	/// <summary>
	/// ファイルが壊れている場合は、ログインし直しになるだけで例外を送出しないことを検証します。
	/// </summary>
	/// <param name="content">ファイルの内容</param>
	[Theory]
	[InlineData("{")]
	[InlineData("null")]
	[InlineData("[null,{\"key\":null}]")]
	public void Load_BrokenFile_ReturnsEmpty(string content) {
		Directory.CreateDirectory(this._directory);
		File.WriteAllText(this.FilePath, content);

		this.CreateAccessControl().GetSessions().ShouldBeEmpty();
	}

	/// <summary>
	/// 保存したセッションを読み込んだ状態の <see cref="WebViewerAccessControl"/> を作成します。
	/// </summary>
	/// <returns>アクセス制御</returns>
	private WebViewerAccessControl CreateAccessControl() {
		return new WebViewerAccessControl(this._timeProvider, new WebViewerSessionStore(this._directory, NullLogger.Instance));
	}

	/// <summary>
	/// ログインして 1 回使います。
	/// </summary>
	/// <param name="accessControl">アクセス制御</param>
	/// <param name="deviceName">端末の名前</param>
	/// <returns>セッション ID</returns>
	private static string Login(WebViewerAccessControl accessControl, string deviceName) {
		var sessionId = accessControl.VerifyPin(accessControl.Pin).SessionId.ShouldNotBeNull();
		accessControl.UseSession(sessionId, deviceName).ShouldNotBeNull();
		return sessionId;
	}
}