using MediaDeck.Composition.Interfaces.Services;
using MediaDeck.Composition.Objects;
using MediaDeck.ViewModels.Help;
using Moq;
using R3;
using Shouldly;

namespace MediaDeck.Core.Tests.ViewModels.Help;

/// <summary>
/// <see cref="FeedbackWindowViewModel"/> の単体テスト
/// </summary>
public sealed class FeedbackWindowViewModelTests {
	private const string EnvironmentInfo = "App Version: 1.0.0";
	private const string SampleStatistics = "Total Items: 42\nDatabase Size: 1.50 MB";
	private static readonly TimeSpan DefaultTimeout = TimeSpan.FromSeconds(5);

	/// <summary>
	/// 初期状態で統計情報の添付がオン、環境情報がオン、ログがオフとなり、プレビューに統計情報が入ることを検証します。
	/// </summary>
	[Fact]
	public async Task Constructor_DefaultsAndLoadsStatisticsPreview() {
		// Arrange
		var statsLoaded = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
		var feedback = CreateFeedbackMock(ct => statsLoaded.Task.WaitAsync(ct));
		var filePicker = new Mock<IFilePickerService>();
		var notifications = new Mock<IAppNotificationService>();

		using var vm = new FeedbackWindowViewModel(feedback.Object, filePicker.Object, notifications.Object, new StubStringProvider());
		var previewReady = WaitForPropertyValueAsync(vm.StatisticsPreview, value => value == SampleStatistics);

		// Act
		statsLoaded.SetResult(SampleStatistics);
		await previewReady.WaitAsync(DefaultTimeout);

		// Assert
		vm.IncludeStatisticsInfo.Value.ShouldBeTrue();
		vm.IncludeEnvironmentInfo.Value.ShouldBeTrue();
		vm.IncludeLogs.Value.ShouldBeFalse();
		vm.StatisticsPreview.Value.ShouldBe(SampleStatistics);
		await WaitForPropertyValueAsync(vm.IsLoadingStatistics, loading => !loading).WaitAsync(DefaultTimeout);
		feedback.Verify(x => x.GetStatisticsInfoAsync(It.IsAny<CancellationToken>()), Times.Once);
	}

	/// <summary>
	/// 統計情報チェックがオンのとき、送信ペイロードに統計テキストが含まれることを検証します。
	/// </summary>
	[Fact]
	public async Task Submit_WhenIncludeStatisticsIsTrue_SendsStatisticsInfo() {
		// Arrange
		FeedbackPayload? capturedPayload = null;
		var sendCompleted = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
		var feedback = CreateFeedbackMock(_ => Task.FromResult(SampleStatistics));
		feedback.Setup(x => x.SendFeedbackAsync(It.IsAny<FeedbackPayload>(), It.IsAny<CancellationToken>()))
			.Callback<FeedbackPayload, CancellationToken>((payload, _) => capturedPayload = payload)
			.Returns(() => sendCompleted.Task);

		using var vm = new FeedbackWindowViewModel(
			feedback.Object,
			new Mock<IFilePickerService>().Object,
			new Mock<IAppNotificationService>().Object,
			new StubStringProvider());

		await WaitForPropertyValueAsync(vm.StatisticsPreview, value => value == SampleStatistics).WaitAsync(DefaultTimeout);
		await WaitForPropertyValueAsync(vm.IsLoadingStatistics, loading => !loading).WaitAsync(DefaultTimeout);
		vm.Title.Value = "Bug title";
		vm.Description.Value = "Bug description";

		var submitFinished = WaitForSubmitCycleAsync(vm);

		// Act
		vm.SubmitCommand.Execute(Unit.Default);
		sendCompleted.SetResult(true);
		await submitFinished.WaitAsync(DefaultTimeout);

		// Assert
		capturedPayload.ShouldNotBeNull();
		capturedPayload.StatisticsInfo.ShouldBe(SampleStatistics);
	}

	/// <summary>
	/// 統計情報チェックがオフのとき、読み込み完了を待たずに <see cref="FeedbackPayload.StatisticsInfo"/> が <c>null</c> で送信されることを検証します。
	/// </summary>
	[Fact]
	public async Task Submit_WhenIncludeStatisticsIsFalse_SendsNullWithoutWaiting() {
		// Arrange
		var neverCompletingStats = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
		FeedbackPayload? capturedPayload = null;
		var payloadCaptured = new TaskCompletionSource<FeedbackPayload>(TaskCreationOptions.RunContinuationsAsynchronously);
		var feedback = CreateFeedbackMock(ct => neverCompletingStats.Task.WaitAsync(ct));
		feedback.Setup(x => x.SendFeedbackAsync(It.IsAny<FeedbackPayload>(), It.IsAny<CancellationToken>()))
			.Callback<FeedbackPayload, CancellationToken>((payload, _) => {
				capturedPayload = payload;
				payloadCaptured.TrySetResult(payload);
			})
			.ReturnsAsync(true);

		using var vm = new FeedbackWindowViewModel(
			feedback.Object,
			new Mock<IFilePickerService>().Object,
			new Mock<IAppNotificationService>().Object,
			new StubStringProvider());

		vm.IncludeStatisticsInfo.Value = false;
		vm.Title.Value = "Bug title";
		vm.Description.Value = "Bug description";

		var submitFinished = WaitForSubmitCycleAsync(vm);

		// Act
		vm.SubmitCommand.Execute(Unit.Default);
		await payloadCaptured.Task.WaitAsync(DefaultTimeout);
		await submitFinished.WaitAsync(DefaultTimeout);

		// Assert
		capturedPayload.ShouldNotBeNull();
		capturedPayload.StatisticsInfo.ShouldBeNull();
	}

	/// <summary>
	/// 統計読み込み完了前に送信した場合、進行中の読み込みを共有して完了を待ち、統計情報付きで送信されることを検証します。
	/// </summary>
	[Fact]
	public async Task Submit_WhileStatisticsLoading_WaitsForInFlightTaskAndSendsOnce() {
		// Arrange
		var statsStarted = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
		var statsGate = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
		var payloadCaptured = new TaskCompletionSource<FeedbackPayload>(TaskCreationOptions.RunContinuationsAsynchronously);
		var feedback = CreateFeedbackMock(ct => {
			statsStarted.TrySetResult(true);
			return statsGate.Task.WaitAsync(ct);
		});
		feedback.Setup(x => x.SendFeedbackAsync(It.IsAny<FeedbackPayload>(), It.IsAny<CancellationToken>()))
			.Callback<FeedbackPayload, CancellationToken>((payload, _) => payloadCaptured.TrySetResult(payload))
			.ReturnsAsync(true);

		using var vm = new FeedbackWindowViewModel(
			feedback.Object,
			new Mock<IFilePickerService>().Object,
			new Mock<IAppNotificationService>().Object,
			new StubStringProvider());

		await statsStarted.Task.WaitAsync(DefaultTimeout);
		vm.Title.Value = "Bug title";
		vm.Description.Value = "Bug description";

		var submitting = WaitForPropertyValueAsync(vm.IsSubmitting, value => value);
		var submitFinished = WaitForSubmitCycleAsync(vm);

		// Act
		vm.SubmitCommand.Execute(Unit.Default);
		await submitting.WaitAsync(DefaultTimeout);
		payloadCaptured.Task.IsCompleted.ShouldBeFalse();

		statsGate.SetResult(SampleStatistics);
		var payload = await payloadCaptured.Task.WaitAsync(DefaultTimeout);
		await submitFinished.WaitAsync(DefaultTimeout);

		// Assert
		payload.StatisticsInfo.ShouldBe(SampleStatistics);
		feedback.Verify(x => x.GetStatisticsInfoAsync(It.IsAny<CancellationToken>()), Times.Once);
	}

	/// <summary>
	/// 統計情報の取得が例外を投げた場合でもクラッシュせず、送信時に <see cref="FeedbackPayload.StatisticsInfo"/> が <c>null</c> で送信できることを検証します。
	/// </summary>
	[Fact]
	public async Task Submit_WhenStatisticsLoadThrows_SendsNullAndDoesNotThrow() {
		// Arrange
		var firstCallFailed = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
		var payloadCaptured = new TaskCompletionSource<FeedbackPayload>(TaskCreationOptions.RunContinuationsAsynchronously);
		var feedback = CreateFeedbackMock(_ => {
			firstCallFailed.TrySetResult(true);
			return Task.FromException<string>(new InvalidOperationException("DB unavailable"));
		});
		feedback.Setup(x => x.SendFeedbackAsync(It.IsAny<FeedbackPayload>(), It.IsAny<CancellationToken>()))
			.Callback<FeedbackPayload, CancellationToken>((payload, _) => payloadCaptured.TrySetResult(payload))
			.ReturnsAsync(true);

		using var vm = new FeedbackWindowViewModel(
			feedback.Object,
			new Mock<IFilePickerService>().Object,
			new Mock<IAppNotificationService>().Object,
			new StubStringProvider());

		await firstCallFailed.Task.WaitAsync(DefaultTimeout);
		await WaitForPropertyValueAsync(vm.IsLoadingStatistics, loading => !loading).WaitAsync(DefaultTimeout);

		vm.StatisticsPreview.Value.ShouldBeEmpty();
		vm.Title.Value = "Bug title";
		vm.Description.Value = "Bug description";

		var submitFinished = WaitForSubmitCycleAsync(vm);

		// Act
		vm.SubmitCommand.Execute(Unit.Default);
		var payload = await payloadCaptured.Task.WaitAsync(DefaultTimeout);
		await submitFinished.WaitAsync(DefaultTimeout);

		// Assert
		payload.StatisticsInfo.ShouldBeNull();
		vm.IsLoadingStatistics.Value.ShouldBeFalse();
	}

	/// <summary>
	/// 統計情報の取得が空文字列を返した場合、送信時に <see cref="FeedbackPayload.StatisticsInfo"/> が <c>null</c> になることを検証します。
	/// </summary>
	[Fact]
	public async Task Submit_WhenStatisticsLoadReturnsEmpty_SendsNull() {
		// Arrange
		var statsReturned = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
		var payloadCaptured = new TaskCompletionSource<FeedbackPayload>(TaskCreationOptions.RunContinuationsAsynchronously);
		var feedback = CreateFeedbackMock(_ => {
			statsReturned.TrySetResult(true);
			return Task.FromResult(string.Empty);
		});
		feedback.Setup(x => x.SendFeedbackAsync(It.IsAny<FeedbackPayload>(), It.IsAny<CancellationToken>()))
			.Callback<FeedbackPayload, CancellationToken>((payload, _) => payloadCaptured.TrySetResult(payload))
			.ReturnsAsync(true);

		using var vm = new FeedbackWindowViewModel(
			feedback.Object,
			new Mock<IFilePickerService>().Object,
			new Mock<IAppNotificationService>().Object,
			new StubStringProvider());

		await statsReturned.Task.WaitAsync(DefaultTimeout);
		await WaitForPropertyValueAsync(vm.IsLoadingStatistics, loading => !loading).WaitAsync(DefaultTimeout);

		vm.Title.Value = "Bug title";
		vm.Description.Value = "Bug description";

		var submitFinished = WaitForSubmitCycleAsync(vm);

		// Act
		vm.SubmitCommand.Execute(Unit.Default);
		var payload = await payloadCaptured.Task.WaitAsync(DefaultTimeout);
		await submitFinished.WaitAsync(DefaultTimeout);

		// Assert
		payload.StatisticsInfo.ShouldBeNull();
		vm.IsLoadingStatistics.Value.ShouldBeFalse();
	}

	/// <summary>
	/// <see cref="FeedbackWindowViewModel.Dispose"/> 時に進行中の統計読み込みのキャンセルトークンがキャンセルされることを検証します。
	/// </summary>
	[Fact]
	public async Task Dispose_CancelsInFlightStatisticsLoad() {
		// Arrange
		var statsStarted = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
		var cancelled = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
		var feedback = CreateFeedbackMock(ct => {
			statsStarted.TrySetResult(true);
			ct.Register(() => cancelled.TrySetResult(true));
			return new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously).Task.WaitAsync(ct);
		});

		var vm = new FeedbackWindowViewModel(
			feedback.Object,
			new Mock<IFilePickerService>().Object,
			new Mock<IAppNotificationService>().Object,
			new StubStringProvider());

		await statsStarted.Task.WaitAsync(DefaultTimeout);

		// Act
		vm.Dispose();

		// Assert
		(await cancelled.Task.WaitAsync(DefaultTimeout)).ShouldBeTrue();
	}

	/// <summary>
	/// テスト用の <see cref="IFeedbackService"/> モックを作成します。
	/// </summary>
	/// <param name="getStatistics">統計取得の振る舞い</param>
	/// <returns>作成されたモック</returns>
	private static Mock<IFeedbackService> CreateFeedbackMock(Func<CancellationToken, Task<string>> getStatistics) {
		var mock = new Mock<IFeedbackService>();
		mock.Setup(x => x.GetEnvironmentInfo()).Returns(EnvironmentInfo);
		mock.Setup(x => x.GetRecentLogsAsync(It.IsAny<int>(), It.IsAny<CancellationToken>())).ReturnsAsync(string.Empty);
		mock.Setup(x => x.GetStatisticsInfoAsync(It.IsAny<CancellationToken>())).Returns(getStatistics);
		return mock;
	}

	/// <summary>
	/// 指定した条件を満たす値がプロパティへ設定されるまで待機します。
	/// </summary>
	/// <typeparam name="T">プロパティ値の型</typeparam>
	/// <param name="property">監視対象プロパティ</param>
	/// <param name="predicate">完了条件</param>
	/// <returns>条件達成時に完了するタスク</returns>
	private static async Task WaitForPropertyValueAsync<T>(BindableReactiveProperty<T> property, Func<T, bool> predicate) {
		if (predicate(property.Value)) {
			return;
		}

		var tcs = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
		using var subscription = property.Subscribe(value => {
			if (predicate(value)) {
				tcs.TrySetResult(true);
			}
		});
		if (predicate(property.Value)) {
			tcs.TrySetResult(true);
		}
		await tcs.Task;
	}

	/// <summary>
	/// <see cref="FeedbackWindowViewModel.IsSubmitting"/> が <c>true</c> を経由して <c>false</c> に戻るまで待機します。
	/// </summary>
	/// <param name="vm">対象の ViewModel</param>
	/// <returns>送信サイクル完了時に完了するタスク</returns>
	private static async Task WaitForSubmitCycleAsync(FeedbackWindowViewModel vm) {
		var seenSubmitting = false;
		var tcs = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
		using var subscription = vm.IsSubmitting.Subscribe(isSubmitting => {
			if (isSubmitting) {
				seenSubmitting = true;
			} else if (seenSubmitting) {
				tcs.TrySetResult(true);
			}
		});
		await tcs.Task;
	}
}