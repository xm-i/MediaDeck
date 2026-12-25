using MediaDeck.Composition.Interfaces.Threading;
using MediaDeck.Core.Services.AutoSave;
using MediaDeck.Core.Stores.Config;
using MediaDeck.Core.Stores.State;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Shouldly;

namespace MediaDeck.Core.Tests.Services.AutoSave;

/// <summary>
/// <see cref="StoreAutoSaveService"/> の単体テストクラス
/// </summary>
public class StoreAutoSaveServiceTests {
	private readonly Mock<IStateStore> _stateStore = new();
	private readonly Mock<IConfigStore> _configStore = new();
	private readonly Mock<IUiDispatcher> _uiDispatcher = new();
	private bool _isOnUiThread;

	/// <summary>
	/// <see cref="StoreAutoSaveServiceTests"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	public StoreAutoSaveServiceTests() {
		this._uiDispatcher.Setup(x => x.RunAsync(It.IsAny<Action>())).Returns<Action>(action => {
			this._isOnUiThread = true;
			action();
			this._isOnUiThread = false;
			return Task.CompletedTask;
		});
	}

	/// <summary>
	/// 設定と状態の両方を UI スレッドで写し取り、書き込みが終わるまで待つことを確認します。
	/// </summary>
	[Fact]
	public async Task SaveOnceAsync_SavesBothStoresOnUiThreadAndWaitsForCompletion() {
		var writing = new TaskCompletionSource();
		var calledOnUiThread = new List<bool>();
		this._stateStore.Setup(x => x.AutoSaveAsync()).Returns(() => {
			calledOnUiThread.Add(this._isOnUiThread);
			return writing.Task;
		});
		this._configStore.Setup(x => x.AutoSaveAsync()).Returns(() => {
			calledOnUiThread.Add(this._isOnUiThread);
			return Task.CompletedTask;
		});
		using var service = this.CreateService();

		var saveTask = service.SaveOnceAsync(CancellationToken.None);

		calledOnUiThread.ShouldBe([true, true]);
		saveTask.IsCompleted.ShouldBeFalse();
		writing.SetResult();
		await saveTask;
	}

	/// <summary>
	/// 停止したあとに UI スレッドの順番が回ってきても、保存しないことを確認します。
	/// </summary>
	[Fact]
	public async Task SaveOnceAsync_WhenAlreadyStopped_DoesNotSave() {
		using var service = this.CreateService();

		await service.SaveOnceAsync(new CancellationToken(true));

		this._stateStore.Verify(x => x.AutoSaveAsync(), Times.Never);
		this._configStore.Verify(x => x.AutoSaveAsync(), Times.Never);
	}

	/// <summary>
	/// 開始してすぐに停止しても例外にならないことを確認します。
	/// </summary>
	[Fact]
	public void StartAndStop_DoesNotThrow() {
		using var service = this.CreateService();

		Should.NotThrow(() => {
			service.Start();
			service.Stop();
			service.Stop();
		});
	}

	private StoreAutoSaveService CreateService() {
		return new StoreAutoSaveService(this._stateStore.Object, this._configStore.Object, this._uiDispatcher.Object, NullLogger<StoreAutoSaveService>.Instance);
	}
}