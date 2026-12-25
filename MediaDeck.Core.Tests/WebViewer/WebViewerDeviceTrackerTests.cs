using System.Net;
using MediaDeck.WebViewer.Services;
using Shouldly;

namespace MediaDeck.Core.Tests.WebViewer;

/// <summary>
/// <see cref="WebViewerDeviceTracker"/> の単体テスト。
/// </summary>
public sealed class WebViewerDeviceTrackerTests : IDisposable {
	private const string IPhone = "iPhone · Safari";

	private readonly ManualTimeProvider _timeProvider = new();
	private readonly WebViewerDeviceTracker _sut;

	/// <summary>
	/// <see cref="WebViewerDeviceTrackerTests"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	public WebViewerDeviceTrackerTests() {
		this._sut = new WebViewerDeviceTracker(this._timeProvider);
	}

	/// <inheritdoc />
	public void Dispose() {
		this._sut.Dispose();
	}

	/// <summary>
	/// セッションごとに 1 台として新しい順に並べ、ブラウザー以外の名前で届いた要求では端末の名前を変えないことを検証します。
	/// </summary>
	[Fact]
	public void Record_KeepsOneDevicePerSession() {
		this._sut.SetPinRequired(true);
		this._sut.Record("a", IPAddress.Parse("::ffff:192.168.1.5"), IPhone);
		var firstAccess = this._timeProvider.Now;
		this._timeProvider.Now += TimeSpan.FromSeconds(1);
		this._sut.Record("a", IPAddress.Parse("192.168.1.5"), string.Empty);
		this._sut.Devices.CurrentValue.ShouldHaveSingleItem().LastAccessedAt.ShouldBe(firstAccess);

		this._timeProvider.Now += WebViewerDeviceTracker.UpdateInterval;
		this._sut.Record("b", IPAddress.Parse("192.168.1.6"), string.Empty);

		this._sut.Devices.CurrentValue.Select(x => (x.Name, x.Address, x.CanDisconnect))
			.ShouldBe([("", "192.168.1.6", true), ("iPhone · Safari", "192.168.1.5", true)]);
	}

	/// <summary>
	/// PIN なしの端末は IP アドレスごとに記録し、切断できないものとして扱うことを検証します。
	/// </summary>
	[Fact]
	public void Record_WithoutSession_CannotDisconnect() {
		this._sut.Record(null, IPAddress.Parse("192.168.1.5"), IPhone);
		this._sut.SetPinRequired(true);

		var device = this._sut.Devices.CurrentValue.ShouldHaveSingleItem();
		device.CanDisconnect.ShouldBeFalse();
		this._sut.Remove(device.Id).ShouldBeNull();
		this._sut.Devices.CurrentValue.ShouldBeEmpty();
	}

	/// <summary>
	/// 端末を除くとセッションのキーを返し、上限を超えた分は古いものから除くことを検証します。
	/// </summary>
	[Fact]
	public void RemoveAndLimit() {
		for (var i = 0; i <= WebViewerDeviceTracker.MaxDevices; i++) {
			this._sut.Record($"session{i}", IPAddress.Loopback, IPhone);
			this._timeProvider.Now += TimeSpan.FromSeconds(1);
		}

		var devices = this._sut.Devices.CurrentValue;
		devices.Count.ShouldBe(WebViewerDeviceTracker.MaxDevices);
		this._sut.Remove(devices[^1].Id).ShouldBe("session1");
		this._sut.Remove(Guid.NewGuid()).ShouldBeNull();
		this._sut.Clear();
		this._sut.Devices.CurrentValue.ShouldBeEmpty();
	}

	/// <summary>
	/// User-Agent から端末とブラウザーの種類を判定できることを検証します。
	/// </summary>
	/// <param name="userAgent">User-Agent</param>
	/// <param name="expected">名前</param>
	[Theory]
	[InlineData("Mozilla/5.0 (Linux; Android 10; K) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/140.0.0.0 Mobile Safari/537.36", "Android · Chrome")]
	[InlineData("Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/140.0.0.0 Safari/537.36 Edg/140.0.0.0", "Windows · Edge")]
	[InlineData("Mozilla/5.0 (X11; Linux x86_64; rv:140.0) Gecko/20100101 Firefox/140.0", "Linux · Firefox")]
	[InlineData("Mozilla/5.0 (iPhone; CPU iPhone OS 26_0 like Mac OS X) AppleWebKit/605.1.15 (KHTML, like Gecko) Version/26.0 Mobile/15E148 Safari/604.1", "iPhone · Safari")]
	[InlineData("AppleCoreMedia/1.0.0 (iPhone; U; CPU OS 26_0 like Mac OS X)", "")]
	[InlineData("VLC/3.0.21 LibVLC/3.0.21", "")]
	[InlineData(null, "")]
	public void CreateDeviceName_DetectsPlatformAndBrowser(string? userAgent, string expected) {
		WebViewerDeviceTracker.CreateDeviceName(userAgent).ShouldBe(expected);
	}
}