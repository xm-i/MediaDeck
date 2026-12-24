using MediaDeck.Core.Services.Database;
using Shouldly;

namespace MediaDeck.Core.Tests.Services.Database;

/// <summary>
///     <see cref="DatabaseWriteCoordinator"/> のテストクラスです。
/// </summary>
public class DatabaseWriteCoordinatorTests {
	/// <summary>
	///     ExecuteAsyncが操作を正しく実行することを確認します。
	/// </summary>
	[Fact]
	public async Task ExecuteAsync_RunsOperation() {
		// Arrange
		using var coordinator = new DatabaseWriteCoordinator();
		var executed = false;

		// Act
		await coordinator.ExecuteAsync(async ct => {
			await Task.Yield();
			executed = true;
		});

		// Assert
		executed.ShouldBeTrue();
	}

	/// <summary>
	///     ExecuteAsync（戻り値あり）が結果を正しく返すことを確認します。
	/// </summary>
	[Fact]
	public async Task ExecuteAsync_WithResult_ReturnsValue() {
		// Arrange
		using var coordinator = new DatabaseWriteCoordinator();

		// Act
		var result = await coordinator.ExecuteAsync(async ct => {
			await Task.Yield();
			return 42;
		});

		// Assert
		result.ShouldBe(42);
	}

	/// <summary>
	///     複数の操作が直列に実行されることを確認します。
	/// </summary>
	[Fact]
	public async Task ExecuteAsync_SerializesOperations() {
		// Arrange
		using var coordinator = new DatabaseWriteCoordinator();
		var order = new List<int>();

		// Act
		var task1 = coordinator.ExecuteAsync(async ct => {
			await Task.Delay(50, ct);
			order.Add(1);
		});
		var task2 = coordinator.ExecuteAsync(async ct => {
			order.Add(2);
		});

		await Task.WhenAll(task1, task2);

		// Assert
		order.ShouldBe([1, 2]);
	}

	/// <summary>
	///     nullの操作が渡された場合、ArgumentNullExceptionがスローされることを確認します。
	/// </summary>
	[Fact]
	public async Task ExecuteAsync_NullOperation_ThrowsArgumentNullException() {
		// Arrange
		using var coordinator = new DatabaseWriteCoordinator();

		// Act & Assert
		await Should.ThrowAsync<ArgumentNullException>(() =>
			coordinator.ExecuteAsync((Func<CancellationToken, Task>)null!));
	}

	/// <summary>
	///     キャンセルトークンが尊重されることを確認します。
	/// </summary>
	[Fact]
	public async Task ExecuteAsync_CancelledToken_ThrowsOperationCanceledException() {
		// Arrange
		using var coordinator = new DatabaseWriteCoordinator();
		using var cts = new CancellationTokenSource();
		cts.Cancel();

		// Act & Assert
		await Should.ThrowAsync<OperationCanceledException>(() =>
			coordinator.ExecuteAsync(async ct => {
				await Task.Delay(1000, ct);
			}, cts.Token));
	}

	/// <summary>
	///     停止後は、実行中・待機中の書き込みがすべて終わるまで待ち、新しい書き込みを受け付けないことを確認します。
	/// </summary>
	[Fact]
	public async Task StopAsync_WaitsForAcceptedOperationsAndRejectsNewOnes() {
		// Arrange
		using var coordinator = new DatabaseWriteCoordinator();
		var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
		var completed = new List<int>();
		var running = coordinator.ExecuteAsync(async _ => {
			await gate.Task;
			completed.Add(1);
		});
		var waiting = coordinator.ExecuteAsync(_ => {
			completed.Add(2);
			return Task.CompletedTask;
		});

		// Act
		var stop = coordinator.StopAsync();

		// Assert
		stop.IsCompleted.ShouldBeFalse();
		await Should.ThrowAsync<OperationCanceledException>(() => coordinator.ExecuteAsync(_ => Task.CompletedTask));
		gate.SetResult();
		await stop.WaitAsync(TimeSpan.FromSeconds(5));
		await Task.WhenAll(running, waiting);
		completed.ShouldBe([1, 2]);
	}

	/// <summary>
	///     書き込みが無い場合や、書き込みが失敗した場合でも停止が完了することを確認します。
	/// </summary>
	[Fact]
	public async Task StopAsync_WhenIdleOrOperationFailed_Completes() {
		// Arrange
		using var coordinator = new DatabaseWriteCoordinator();
		await Should.ThrowAsync<InvalidOperationException>(() =>
			coordinator.ExecuteAsync(_ => Task.FromException(new InvalidOperationException())));

		// Act & Assert
		await coordinator.StopAsync().WaitAsync(TimeSpan.FromSeconds(5));
	}
}