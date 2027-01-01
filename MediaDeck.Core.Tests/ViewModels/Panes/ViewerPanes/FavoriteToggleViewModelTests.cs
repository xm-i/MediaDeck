using MediaDeck.Composition.Database;
using MediaDeck.Composition.Interfaces;
using MediaDeck.Composition.Interfaces.MediaItemTypes.Models;
using MediaDeck.Composition.Interfaces.Services;
using MediaDeck.Composition.Objects;
using MediaDeck.Core.Models.Files;
using MediaDeck.ViewModels.Panes.ViewerPanes;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Shouldly;

namespace MediaDeck.Core.Tests.ViewModels.Panes.ViewerPanes;

/// <summary>
/// <see cref="FavoriteToggleViewModel"/> の単体テスト。
/// </summary>
[Collection(FileNotificationsCollection.Name)]
public sealed class FavoriteToggleViewModelTests {
	private readonly Mock<IDatabaseWriteCoordinator> _coordinator = new();
	private readonly Mock<IAppNotificationService> _notificationService = new();

	/// <summary>
	/// お気に入りでないファイルが混ざっているときはすべて追加し、すべてお気に入りのときだけ外すことを検証します。
	/// </summary>
	[Fact]
	public void Toggle_MixedFiles_AddsAllThenRemovesAll() {
		using var sut = this.CreateViewModel();
		var first = CreateFile(true);
		var second = CreateFile(false);

		sut.Toggle([first, second]);
		SpinWait.SpinUntil(() => first.IsFavorite && second.IsFavorite, TestTimeouts.Wait).ShouldBeTrue();

		sut.Toggle([first, second]);
		SpinWait.SpinUntil(() => !first.IsFavorite && !second.IsFavorite, TestTimeouts.Wait).ShouldBeTrue();
	}

	/// <summary>
	/// 前の保存が終わらないうちに続けて押しても、押した回数だけ順に切り替わり、それぞれ押した時点のファイルに反映されることを検証します。
	/// </summary>
	[Fact]
	public void Toggle_PressedWhileSaving_SwitchesOncePerPress() {
		var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
		this.SetupSave(() => gate.Task);
		using var sut = this.CreateViewModel();
		var applied = new List<(string, bool)>();
		var first = CreateFile(false, x => applied.Add(("first", x)));
		var second = CreateFile(false, x => applied.Add(("second", x)));
		List<IMediaItemModel> selection = [first];

		sut.Toggle(selection);
		sut.Toggle(selection);
		selection[0] = second;
		sut.Toggle(selection);
		selection.Clear();
		gate.SetResult();

		SpinWait.SpinUntil(() => second.IsFavorite, TestTimeouts.Wait).ShouldBeTrue();
		applied.ShouldBe([("first", true), ("first", false), ("second", true)]);
	}

	/// <summary>
	/// メニューから選んだときは、表示されていた項目のとおりに追加・解除し、切り替えにはならないことを検証します。
	/// </summary>
	[Fact]
	public void Set_AppliesSpecifiedValue() {
		using var sut = this.CreateViewModel();
		var file = CreateFile(true);
		var other = CreateFile(false);

		sut.Set([file], true);
		sut.Set([other], true);
		SpinWait.SpinUntil(() => other.IsFavorite, TestTimeouts.Wait).ShouldBeTrue();
		file.IsFavorite.ShouldBeTrue();

		sut.Set([file, other], false);
		SpinWait.SpinUntil(() => !file.IsFavorite && !other.IsFavorite, TestTimeouts.Wait).ShouldBeTrue();
	}

	/// <summary>
	/// キー操作では、追加したか外したかを件数と一緒に返し、そのとおりに保存することを検証します。
	/// </summary>
	[Fact]
	public void ToggleByShortcut_ReturnsFeedbackMatchingSavedValue() {
		using var sut = this.CreateViewModel();
		var first = CreateFile(true);
		var second = CreateFile(false);

		var added = sut.ToggleByShortcut([first, second]);
		SpinWait.SpinUntil(() => second.IsFavorite, TestTimeouts.Wait).ShouldBeTrue();
		var removed = sut.ToggleByShortcut([first]);
		SpinWait.SpinUntil(() => !first.IsFavorite, TestTimeouts.Wait).ShouldBeTrue();

		added.ShouldNotBeNull().Text.ShouldStartWith("FavoriteShortcut_Added (");
		removed.ShouldNotBeNull().Text.ShouldBe("FavoriteShortcut_Removed");
		sut.ToggleByShortcut([]).ShouldBeNull();
	}

	/// <summary>
	/// 対象のファイルがないときは保存しないことを検証します。
	/// </summary>
	[Fact]
	public void Toggle_NoFiles_DoesNothing() {
		using var sut = this.CreateViewModel();

		sut.Toggle([]);

		this._coordinator.VerifyNoOtherCalls();
	}

	/// <summary>
	/// 保存に失敗したらエラーを知らせて値を変えず、続けて押された分は保存することを検証します。
	/// </summary>
	[Fact]
	public void Toggle_SaveFails_NotifiesAndKeepsSavingFollowingRequests() {
		var saves = 0;
		this.SetupSave(() => Interlocked.Increment(ref saves) == 1 ? Task.FromException(new IOException("disk full")) : Task.CompletedTask);
		using var sut = this.CreateViewModel();
		var failed = CreateFile(false);
		var succeeded = CreateFile(false);

		sut.Toggle([failed]);
		sut.Toggle([succeeded]);

		SpinWait.SpinUntil(() => succeeded.IsFavorite, TestTimeouts.Wait).ShouldBeTrue();
		failed.IsFavorite.ShouldBeFalse();
		this._notificationService.Verify(
			x => x.Notify(It.Is<AppNotification>(n => n.Severity == NotificationSeverity.Error && n.Message == "Favorite_SaveFailed_Message")),
			Times.Once);
	}

	/// <summary>
	/// DB への保存の結果を差し替えます。
	/// </summary>
	/// <param name="save">保存 1 回分の結果を返す関数</param>
	private void SetupSave(Func<Task> save) {
		this._coordinator
			.Setup(x => x.ExecuteAsync(It.IsAny<Func<CancellationToken, Task>>(), It.IsAny<CancellationToken>()))
			.Returns(() => save());
	}

	/// <summary>
	/// テスト対象の ViewModel を作成します。
	/// </summary>
	/// <returns>ViewModel</returns>
	private FavoriteToggleViewModel CreateViewModel() {
		var stringProvider = new Mock<IStringProvider>();
		stringProvider.Setup(x => x.GetString(It.IsAny<string>())).Returns((string key) => key);
		return new FavoriteToggleViewModel(
			new MediaItemFavoriteEditor(Mock.Of<IDbContextFactory<MediaDeckDbContext>>(), this._coordinator.Object),
			this._notificationService.Object,
			stringProvider.Object,
			NullLogger<FavoriteToggleViewModel>.Instance);
	}

	/// <summary>
	/// ファイルを作成します。
	/// </summary>
	/// <param name="isFavorite">最初にお気に入りかどうか</param>
	/// <param name="onChanged">お気に入りが書き換えられたときに呼ばれる処理</param>
	/// <returns>ファイル</returns>
	private static IMediaItemModel CreateFile(bool isFavorite, Action<bool>? onChanged = null) {
		var file = new Mock<IMediaItemModel>();
		file.SetupGet(x => x.IsFavorite).Returns(() => Volatile.Read(ref isFavorite));
		file.SetupSet(x => x.IsFavorite = It.IsAny<bool>()).Callback((bool value) => {
			onChanged?.Invoke(value);
			Volatile.Write(ref isFavorite, value);
		});
		return file.Object;
	}
}