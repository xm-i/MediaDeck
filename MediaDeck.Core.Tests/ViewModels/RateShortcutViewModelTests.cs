using MediaDeck.Composition.Database;
using MediaDeck.Composition.Interfaces;
using MediaDeck.Composition.Interfaces.MediaItemTypes.Models;
using MediaDeck.Composition.Interfaces.MediaItemTypes.ViewModels;
using MediaDeck.Composition.Interfaces.Services;
using MediaDeck.Composition.Objects;
using MediaDeck.Composition.Stores.Config.Model;
using MediaDeck.Core.Models.Files;
using MediaDeck.ViewModels.Panes.ViewerPanes;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Shouldly;

namespace MediaDeck.Core.Tests.ViewModels;

/// <summary>
/// <see cref="RateShortcutViewModel"/> の単体テスト。
/// </summary>
public sealed class RateShortcutViewModelTests {
	private static readonly TimeSpan SaveTimeout = TimeSpan.FromSeconds(10);

	private readonly UiConfigModel _uiConfig = new();
	private readonly Mock<IDatabaseWriteCoordinator> _coordinator = new();
	private readonly Mock<IAppNotificationService> _notificationService = new();

	/// <summary>
	/// 数字キーとテンキーの 1～5 が評価に、0 が未評価（-1）になり、それ以外のキーは対象外であることを検証します。
	/// </summary>
	/// <param name="virtualKeyCode">仮想キーコード</param>
	/// <param name="expected">対応する評価</param>
	[Theory]
	[InlineData(0x30, -1)]
	[InlineData(0x31, 1)]
	[InlineData(0x35, 5)]
	[InlineData(0x60, -1)]
	[InlineData(0x61, 1)]
	[InlineData(0x65, 5)]
	[InlineData(0x36, null)]
	[InlineData(0x39, null)]
	[InlineData(0x66, null)]
	[InlineData(0x69, null)]
	[InlineData(0x6A, null)]
	[InlineData(0x2F, null)]
	[InlineData(0x41, null)]
	[InlineData(0x5F, null)]
	[InlineData(0x0D, null)]
	[InlineData(0, null)]
	public void GetRate_MapsDigitKeysOnly(int virtualKeyCode, int? expected) {
		RateShortcutViewModel.GetRate(virtualKeyCode).ShouldBe(expected);
	}

	/// <summary>
	/// 設定がオンで、スライドショー中でなく、次のファイルがあるときだけ進むことを検証します。
	/// </summary>
	/// <param name="isEnabled">評価を付けたら次へ進む設定</param>
	/// <param name="currentIndex">今のファイルの位置</param>
	/// <param name="count">読み込み済みのファイル数</param>
	/// <param name="isSlideshowRunning">スライドショー中かどうか</param>
	/// <param name="expected">期待する判断</param>
	[Theory]
	[InlineData(true, 0, 3, false, RateAdvance.Next)]
	[InlineData(true, 1, 3, false, RateAdvance.Next)]
	[InlineData(true, 2, 3, false, RateAdvance.ReachedEnd)]
	[InlineData(true, 0, 1, false, RateAdvance.ReachedEnd)]
	[InlineData(true, -1, 3, false, RateAdvance.Stay)]
	[InlineData(true, 0, 3, true, RateAdvance.Stay)]
	[InlineData(true, 2, 3, true, RateAdvance.Stay)]
	[InlineData(false, 0, 3, false, RateAdvance.Stay)]
	[InlineData(false, 2, 3, false, RateAdvance.Stay)]
	public void DecideAdvance_DependsOnSettingSlideshowAndPosition(bool isEnabled, int currentIndex, int count, bool isSlideshowRunning, RateAdvance expected) {
		this._uiConfig.AdvanceAfterRating.Value = isEnabled;
		using var sut = this.CreateViewModel();

		sut.DecideAdvance(currentIndex, count, isSlideshowRunning).ShouldBe(expected);
	}

	/// <summary>
	/// 画面には星（未評価は文言）と、複数のときだけ件数を出し、読み上げでは評価を数字にすることを検証します。
	/// </summary>
	/// <param name="count">対象のファイル数</param>
	/// <param name="rate">付ける評価</param>
	/// <param name="expectedText">画面に出す文字列</param>
	/// <param name="expectedAnnouncement">読み上げる文</param>
	[Theory]
	[InlineData(1, 3, "★★★", "RateShortcut_AnnouncementFormat(3)")]
	[InlineData(1, -1, "RateShortcut_Unrated", "RateShortcut_Unrated")]
	[InlineData(12, 3, "★★★ (Common_ItemCountFormat(12))", "RateShortcut_AnnouncementFormat(3) (Common_ItemCountFormat(12))")]
	[InlineData(2, -1, "RateShortcut_Unrated (Common_ItemCountFormat(2))", "RateShortcut_Unrated (Common_ItemCountFormat(2))")]
	public void Apply_ReturnsFeedback(int count, int rate, string expectedText, string expectedAnnouncement) {
		using var sut = this.CreateViewModel();

		var feedback = sut.Apply([.. Enumerable.Range(0, count).Select(_ => CreateItem(CreateFile(1)))], rate);

		feedback.ShouldBe(new RateFeedback(expectedText, null, expectedAnnouncement));
	}

	/// <summary>
	/// 最後のファイルで進めなかったときだけ、そのことを補足に添えて読み上げにも含めることを検証します。
	/// </summary>
	[Fact]
	public void Apply_ReachedEnd_AddsNote() {
		using var sut = this.CreateViewModel();
		var item = CreateItem(CreateFile(1));

		sut.Apply([item], 4, RateAdvance.Next).ShouldNotBeNull().Note.ShouldBeNull();
		sut.Apply([item], 4, RateAdvance.ReachedEnd).ShouldBe(new RateFeedback(
			"★★★★",
			"RateShortcut_LastLoadedFile",
			"RateShortcut_AnnouncementFormat(4), RateShortcut_LastLoadedFile"));
	}

	/// <summary>
	/// 対象のファイルがないときは、結果を出さず保存もしないことを検証します。
	/// </summary>
	[Fact]
	public void Apply_NoFiles_DoesNothing() {
		using var sut = this.CreateViewModel();

		sut.Apply([], 3).ShouldBeNull();

		this._coordinator.VerifyNoOtherCalls();
	}

	/// <summary>
	/// 前の保存が終わらないうちに続けて押しても、1 つずつ押した順に保存し、それぞれ押した時点のファイルに付けることを検証します。
	/// </summary>
	[Fact]
	public void Apply_PressedWhileSaving_SavesInOrderToFilesAtThatTime() {
		var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
		this.SetupSave(() => gate.Task);
		using var sut = this.CreateViewModel();
		var applied = new List<(string, int)>();
		var first = CreateFile(-1, x => applied.Add(("first", x)));
		var second = CreateFile(-1, x => applied.Add(("second", x)));
		var third = CreateFile(-1, x => applied.Add(("third", x)));
		IMediaItemViewModel[] selection = [CreateItem(first)];

		sut.Apply(selection, 3);
		selection[0] = CreateItem(second);
		sut.Apply(selection, 5);
		sut.Apply([CreateItem(first)], 2);
		selection[0] = CreateItem(third);

		SpinWait.SpinUntil(() => this._coordinator.Invocations.Count > 0, SaveTimeout).ShouldBeTrue();
		this._coordinator.Invocations.Count.ShouldBe(1);
		first.Rate.ShouldBe(-1);
		gate.SetResult();

		SpinWait.SpinUntil(() => first.Rate == 2, SaveTimeout).ShouldBeTrue();
		applied.ShouldBe([("first", 3), ("second", 5), ("first", 2)]);
	}

	/// <summary>
	/// 保存に失敗したらエラーを知らせて値を変えず、続けて押された分は保存することを検証します。
	/// </summary>
	[Fact]
	public void Apply_SaveFails_NotifiesAndKeepsSavingFollowingRequests() {
		var saves = 0;
		this.SetupSave(() => Interlocked.Increment(ref saves) == 1 ? Task.FromException(new IOException("disk full")) : Task.CompletedTask);
		using var sut = this.CreateViewModel();
		var failed = CreateFile(1);
		var succeeded = CreateFile(1);

		sut.Apply([CreateItem(failed)], 4);
		sut.Apply([CreateItem(succeeded)], 5);

		SpinWait.SpinUntil(() => succeeded.Rate == 5, SaveTimeout).ShouldBeTrue();
		failed.Rate.ShouldBe(1);
		this._notificationService.Verify(
			x => x.Notify(It.Is<AppNotification>(n => n.Severity == NotificationSeverity.Error && n.Message == "RateShortcut_SaveFailed_Message")),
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
	private RateShortcutViewModel CreateViewModel() {
		var stringProvider = new Mock<IStringProvider>();
		stringProvider.Setup(x => x.GetString(It.IsAny<string>())).Returns((string key) => key);
		stringProvider.Setup(x => x.GetString(It.IsAny<string>(), It.IsAny<object?[]>()))
			.Returns((string key, object?[] args) => $"{key}({string.Join('|', args)})");
		stringProvider.Setup(x => x.GetPluralString(It.IsAny<string>(), It.IsAny<long>(), It.IsAny<object?[]>()))
			.Returns((string key, long _, object?[] args) => $"{key}({string.Join('|', args)})");
		return new RateShortcutViewModel(
			new MediaItemRateEditor(Mock.Of<IDbContextFactory<MediaDeckDbContext>>(), this._coordinator.Object),
			this._uiConfig,
			this._notificationService.Object,
			stringProvider.Object,
			NullLogger<RateShortcutViewModel>.Instance);
	}

	/// <summary>
	/// 指定したファイルを持つ一覧のアイテムを作成します。
	/// </summary>
	/// <param name="file">ファイル</param>
	/// <returns>一覧のアイテム</returns>
	private static IMediaItemViewModel CreateItem(IMediaItemModel file) {
		var item = new Mock<IMediaItemViewModel>();
		item.SetupGet(x => x.FileModel).Returns(file);
		return item.Object;
	}

	/// <summary>
	/// ファイルを作成します。
	/// </summary>
	/// <param name="rate">最初の評価</param>
	/// <param name="onRateChanged">評価が書き換えられたときに呼ばれる処理</param>
	/// <returns>ファイル</returns>
	private static IMediaItemModel CreateFile(int rate, Action<int>? onRateChanged = null) {
		var file = new Mock<IMediaItemModel>();
		file.SetupGet(x => x.Rate).Returns(() => Volatile.Read(ref rate));
		file.SetupSet(x => x.Rate = It.IsAny<int>()).Callback((int value) => {
			onRateChanged?.Invoke(value);
			Volatile.Write(ref rate, value);
		});
		return file.Object;
	}
}