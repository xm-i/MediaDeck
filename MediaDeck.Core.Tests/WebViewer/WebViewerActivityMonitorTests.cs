using MediaDeck.WebViewer.Services;
using Shouldly;

namespace MediaDeck.Core.Tests.WebViewer;

/// <summary>
/// <see cref="WebViewerActivityMonitor"/> の単体テスト。
/// </summary>
public sealed class WebViewerActivityMonitorTests : IDisposable {
	private readonly ManualTimeProvider _timeProvider = new();
	private readonly WebViewerActivityMonitor _sut;
	private int _resetCount;

	/// <summary>
	/// <see cref="WebViewerActivityMonitorTests"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	public WebViewerActivityMonitorTests() {
		this._sut = new WebViewerActivityMonitor(this._timeProvider, () => this._resetCount++);
	}

	/// <inheritdoc />
	public void Dispose() {
		this._sut.Dispose();
	}

	/// <summary>
	/// 設定がオンの場合だけ自動スリープまでの時間を数え直し、続けて届いた要求では何度も数え直さないことを検証します。
	/// </summary>
	[Fact]
	public void BeginRequest_ResetsIdleTimerAtIntervalOnlyWhenEnabled() {
		this.Request();
		this._resetCount.ShouldBe(0);

		this._sut.IsKeepAwakeEnabled = true;
		this.Request();
		this.Request();
		this._resetCount.ShouldBe(1);

		this._timeProvider.Now += WebViewerActivityMonitor.ResetInterval;
		this.Request();
		this._resetCount.ShouldBe(2);
	}

	/// <summary>
	/// 要求を 1 回処理します。
	/// </summary>
	private void Request() {
		this._sut.BeginRequest();
		this._sut.EndRequest();
	}
}