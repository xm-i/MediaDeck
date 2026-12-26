using MediaDeck.Composition.Interfaces.Services;
using MediaDeck.Composition.Objects;
using MediaDeck.ViewModels.Tools;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Shouldly;

namespace MediaDeck.Core.Tests.ViewModels.Tools;

/// <summary>
/// <see cref="ViewHistoryMaintenanceViewModel"/> の単体テスト。
/// </summary>
public sealed class ViewHistoryMaintenanceViewModelTests : IDisposable {
	private readonly Mock<IMediaViewHistoryService> _service = new();
	private readonly Mock<IAppNotificationService> _notification = new();
	private readonly ViewHistoryMaintenanceViewModel _viewModel;

	/// <summary>
	/// <see cref="ViewHistoryMaintenanceViewModelTests"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	public ViewHistoryMaintenanceViewModelTests() {
		this._viewModel = new ViewHistoryMaintenanceViewModel(
			this._service.Object,
			this._notification.Object,
			new StubStringProvider(),
			NullLogger<ViewHistoryMaintenanceViewModel>.Instance);
	}

	/// <inheritdoc />
	public void Dispose() {
		this._viewModel.Dispose();
	}

	/// <summary>
	/// 消去が終わるまで次の消去を受け付けず、成功と失敗をそれぞれのメッセージで伝えることを検証します。
	/// </summary>
	[Fact]
	public async Task ClearAsync_ReportsResultAndIgnoresRepeatedCalls() {
		var clearing = new TaskCompletionSource();
		this._service.Setup(x => x.ClearAsync()).Returns(clearing.Task);

		var first = this._viewModel.ClearAsync();
		this._viewModel.IsBusy.Value.ShouldBeTrue();
		await this._viewModel.ClearAsync();
		this._service.Verify(x => x.ClearAsync(), Times.Once);
		clearing.SetResult();
		await first;
		this._viewModel.IsBusy.Value.ShouldBeFalse();
		this._viewModel.SuccessMessage.Value.ShouldBe("Maintenance_ViewHistoryCleared");
		this._viewModel.ErrorMessage.Value.ShouldBeEmpty();

		this._service.Setup(x => x.ClearAsync()).ThrowsAsync(new InvalidOperationException("write failed"));
		await this._viewModel.ClearAsync();
		this._viewModel.IsBusy.Value.ShouldBeFalse();
		this._viewModel.SuccessMessage.Value.ShouldBeEmpty();
		this._viewModel.ErrorMessage.Value.ShouldBe("Maintenance_ViewHistoryClearError");
		this._notification.Verify(x => x.Notify(It.IsAny<AppNotification>()), Times.Never);
	}

	/// <summary>
	/// 消去中に画面が閉じられた場合、例外にせず、成功と失敗のどちらも通知で伝えることを検証します。
	/// </summary>
	/// <param name="isFailed">消去に失敗する場合は <c>true</c></param>
	/// <param name="expectedMessage">通知するメッセージ</param>
	/// <param name="expectedSeverity">通知の重要度</param>
	[Theory]
	[InlineData(false, "Maintenance_ViewHistoryCleared", NotificationSeverity.Success)]
	[InlineData(true, "Maintenance_ViewHistoryClearError", NotificationSeverity.Error)]
	public async Task ClearAsync_WhenDisposedWhileClearing_NotifiesResult(bool isFailed, string expectedMessage, NotificationSeverity expectedSeverity) {
		var clearing = new TaskCompletionSource();
		this._service.Setup(x => x.ClearAsync()).Returns(clearing.Task);

		var task = this._viewModel.ClearAsync();
		this._viewModel.Dispose();
		if (isFailed) {
			clearing.SetException(new InvalidOperationException("write failed"));
		} else {
			clearing.SetResult();
		}
		await task;

		this._notification.Verify(x => x.Notify(It.Is<AppNotification>(n => n.Message == expectedMessage && n.Severity == expectedSeverity)), Times.Once);
	}
}