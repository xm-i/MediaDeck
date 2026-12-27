using MediaDeck.Composition.Database;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces;
using MediaDeck.Composition.Interfaces.MediaItemTypes.Models;
using MediaDeck.Composition.Interfaces.Services;
using MediaDeck.Core.Models.Files;
using MediaDeck.ViewModels.Panes.DetailPanes;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using R3;
using Shouldly;

namespace MediaDeck.Core.Tests.ViewModels;

/// <summary>
/// <see cref="PropertiesDetailViewModel"/> の単体テスト。
/// </summary>
[Collection(FileNotificationsCollection.Name)]
public sealed class PropertiesDetailViewModelTests : IDisposable {
	private static long _lastFileId;
	private readonly SqliteTestDbFactory _dbFactory = new();

	/// <summary>
	/// テストで使ったリソースを破棄します。
	/// </summary>
	public void Dispose() {
		this._dbFactory.Dispose();
	}

	/// <summary>
	/// 複数選択時だけ、件数と種別の内訳を表示することを検証します。
	/// </summary>
	[Fact]
	public void SelectionSummary_IsShownOnlyForMultipleSelection() {
		using var sut = this.CreateViewModel();

		sut.TargetFiles.Value = [CreateFile(-1)];
		sut.IsMultipleSelection.Value.ShouldBeFalse();
		sut.SelectedCountText.Value.ShouldBeEmpty();
		sut.MediaTypeSummary.Value.ShouldBeEmpty();

		sut.TargetFiles.Value = [CreateFile(-1, MediaType.Video), CreateFile(-1), CreateFile(-1)];
		sut.IsMultipleSelection.Value.ShouldBeTrue();
		sut.SelectedCountText.Value.ShouldBe("Details_Summary_SelectedCountFormat(3)");
		sut.MediaTypeSummary.Value.ShouldBe(
			"Details_Summary_MediaTypeCountFormat(FilterCreator_MediaType_Image|2), Details_Summary_MediaTypeCountFormat(FilterCreator_MediaType_Video|1)");
	}

	/// <summary>
	/// 評価のキャプションに、評価が混ざっているときだけ平均と未評価の件数を示すことを検証します。
	/// </summary>
	[Theory]
	[InlineData(new[] { 4 }, "4")]
	[InlineData(new[] { 4, 4 }, "4")]
	[InlineData(new[] { -1, -1 }, "")]
	[InlineData(new[] { 2, 4 }, "Details_Summary_RateAverageFormat(3)")]
	[InlineData(new[] { 5, -1 }, "Details_Summary_RateAverageFormat(5) (Details_Summary_UnratedCountFormat(1))")]
	public void RateCaption_DescribesMixedRates(int[] rates, string expected) {
		using var sut = this.CreateViewModel();

		sut.TargetFiles.Value = [.. rates.Select(x => CreateFile(x))];

		sut.RateCaption.Value.ShouldBe(expected);
	}

	/// <summary>
	/// 評価が混ざっているときに平均と同じ星を押した場合だけ、評価なしに戻さずその評価にそろえることを検証します。
	/// </summary>
	[Theory]
	[InlineData(new[] { 2, 4 }, -1, 3)]
	[InlineData(new[] { 2, 4 }, 5, 5)]
	[InlineData(new[] { 2, 3 }, -1, -1)]
	[InlineData(new[] { 3, 3 }, -1, -1)]
	[InlineData(new[] { 3 }, -1, -1)]
	public void ResolveInputRate_UnifiesMixedRatesToAverage(int[] rates, double input, double expected) {
		using var sut = this.CreateViewModel();
		sut.TargetFiles.Value = [.. rates.Select(x => CreateFile(x))];

		sut.ResolveInputRate(input).ShouldBe(expected);
	}

	/// <summary>
	/// 説明文は 1 件だけ選択しているときに保存し、複数選択時はどのファイルにも保存しないことを検証します。
	/// </summary>
	[Theory]
	[InlineData(1, true)]
	[InlineData(2, false)]
	public void CommitDescriptionEdit_SavesOnlyForSingleSelection(int count, bool saved) {
		using var sut = this.CreateViewModel();
		var files = Enumerable.Range(0, count).Select(_ => CreateFile(-1)).ToArray();
		sut.TargetFiles.Value = files;

		sut.Description.Value = "new";
		sut.CommitDescriptionEdit();

		Mock.Get(files[0]).Verify(x => x.UpdateDescriptionAsync("new"), saved ? Times.Once() : Times.Never());
	}

	/// <summary>
	/// 説明文を入力したまま別のファイルを選択した場合、入力した内容を元のファイルに保存してから、選択したファイルの説明文を表示することを検証します。
	/// </summary>
	/// <param name="nextDescription">次に選択するファイルの説明文（元のファイルと同じ場合も含む）</param>
	[Theory]
	[InlineData("BBB")]
	[InlineData("AAA")]
	public void TargetFiles_ChangedWhileEditingDescription_SavesInputToPreviousFile(string nextDescription) {
		using var sut = this.CreateViewModel();
		var first = CreateFile(-1, description: "AAA");
		var second = CreateFile(-1, description: nextDescription);
		sut.TargetFiles.Value = [first];

		sut.Description.Value = "typed";
		sut.TargetFiles.Value = [second];

		Mock.Get(first).Verify(x => x.UpdateDescriptionAsync("typed"), Times.Once);
		sut.Description.Value.ShouldBe(nextDescription);

		// フォーカスが外れたことが、選択が切り替わったあとに通知されても、どちらのファイルも書き換えない
		sut.CommitDescriptionEdit();
		Mock.Get(first).Verify(x => x.UpdateDescriptionAsync(It.IsAny<string>()), Times.Once);
		Mock.Get(second).Verify(x => x.UpdateDescriptionAsync(It.IsAny<string>()), Times.Never);
	}

	/// <summary>
	/// 説明文を入力していなければ、選択を切り替えても何も保存しないことを検証します。
	/// </summary>
	[Fact]
	public void TargetFiles_ChangedWithoutInput_DoesNotSaveDescription() {
		using var sut = this.CreateViewModel();
		var first = CreateFile(-1, description: "1 行目\n2 行目");
		sut.TargetFiles.Value = [first];

		// 入力欄が改行の種類を書き換えただけでは、入力したことにならない
		sut.Description.Value = "1 行目\r2 行目";
		sut.TargetFiles.Value = [CreateFile(-1, description: "BBB")];
		sut.CommitDescriptionEdit();

		Mock.Get(first).Verify(x => x.UpdateDescriptionAsync(It.IsAny<string>()), Times.Never);
	}

	/// <summary>
	/// 説明文の入力中に同じファイルが選び直されたり、ほかの項目が変わったりしても、入力中の内容が残り、あとで保存できることを検証します。
	/// </summary>
	[Fact]
	public void Description_WhileEditing_IsKeptWhenSameFileIsReselectedOrChanged() {
		using var sut = this.CreateViewModel();
		var changed = new Subject<Unit>();
		var file = CreateFile(-1, description: "AAA");
		var reloaded = CreateFile(-1, description: "AAA");
		Mock.Get(reloaded).SetupGet(x => x.Id).Returns(file.Id);
		Mock.Get(reloaded).SetupGet(x => x.Changed).Returns(changed);
		sut.TargetFiles.Value = [file];

		sut.Description.Value = "typed";
		sut.TargetFiles.Value = [reloaded];
		Mock.Get(reloaded).SetupGet(x => x.Description).Returns("other");
		changed.OnNext(Unit.Default);

		sut.Description.Value.ShouldBe("typed");
		Mock.Get(file).Verify(x => x.UpdateDescriptionAsync(It.IsAny<string>()), Times.Never);

		sut.CommitDescriptionEdit();
		Mock.Get(reloaded).Verify(x => x.UpdateDescriptionAsync("typed"), Times.Once);
	}

	/// <summary>
	/// 説明文を入力したままタブが閉じられた場合も、入力した内容を保存することを検証します。
	/// </summary>
	[Fact]
	public void Dispose_WhileEditingDescription_SavesInput() {
		var sut = this.CreateViewModel();
		var file = CreateFile(-1, description: "AAA");
		sut.TargetFiles.Value = [file];
		sut.Description.Value = "typed";

		sut.Dispose();
		sut.Dispose();

		Mock.Get(file).Verify(x => x.UpdateDescriptionAsync("typed"), Times.Once);
	}

	/// <summary>
	/// 前の評価の保存を待つ間に選択を変えて別の評価を付けた場合、それぞれ操作した時点のファイルに保存することを検証します。
	/// </summary>
	[Fact]
	public void UpdateRateCommand_SelectionChangedWhileSaving_AppliesToFilesSelectedAtThatTime() {
		var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
		var coordinator = new Mock<IDatabaseWriteCoordinator>();
		coordinator
			.Setup(x => x.ExecuteAsync(It.IsAny<Func<CancellationToken, Task>>(), It.IsAny<CancellationToken>()))
			.Returns(gate.Task);
		using var sut = this.CreateViewModel(new MediaItemRateEditor(Mock.Of<IDbContextFactory<MediaDeckDbContext>>(), coordinator.Object));
		var first = CreateFile(0);
		var second = CreateFile(0);
		var third = CreateFile(0);

		sut.TargetFiles.Value = [first];
		sut.UpdateRateCommand.Execute(3);
		sut.TargetFiles.Value = [second];
		sut.UpdateRateCommand.Execute(5);
		sut.TargetFiles.Value = [third];
		gate.SetResult();

		SpinWait.SpinUntil(() => second.Rate == 5, TestTimeouts.Wait).ShouldBeTrue();
		first.Rate.ShouldBe(3);
		third.Rate.ShouldBe(0);
	}

	private PropertiesDetailViewModel CreateViewModel(MediaItemRateEditor? rateEditor = null) {
		var stringProvider = new Mock<IStringProvider>();
		stringProvider.Setup(x => x.GetString(It.IsAny<string>())).Returns((string key) => key);
		stringProvider.Setup(x => x.GetString(It.IsAny<string>(), It.IsAny<object?[]>()))
			.Returns((string key, object?[] args) => $"{key}({string.Join('|', args)})");
		stringProvider.Setup(x => x.GetPluralString(It.IsAny<string>(), It.IsAny<long>(), It.IsAny<object?[]>()))
			.Returns((string key, long _, object?[] args) => $"{key}({string.Join('|', args)})");
		var model = new PropertiesDetailModel(
			new MediaItemMetadataReader(this._dbFactory),
			rateEditor!,
			new FilePropertyListBuilder(stringProvider.Object),
			NullLogger<PropertiesDetailModel>.Instance);
		return new PropertiesDetailViewModel(model, Mock.Of<IClipboardService>(), null!, stringProvider.Object);
	}

	private static IMediaItemModel CreateFile(int rate, MediaType mediaType = MediaType.Image, string description = "") {
		var file = new Mock<IMediaItemModel>();
		file.SetupGet(x => x.Id).Returns(Interlocked.Increment(ref _lastFileId));
		file.SetupProperty(x => x.Rate, rate);
		file.SetupGet(x => x.MediaType).Returns(mediaType);
		file.SetupGet(x => x.FilePath).Returns("C:\\test\\file.jpg");
		file.SetupGet(x => x.Description).Returns(description);
		file.Setup(x => x.UpdateDescriptionAsync(It.IsAny<string>())).Returns(Task.CompletedTask);
		file.SetupGet(x => x.Properties).Returns([]);
		file.SetupGet(x => x.Changed).Returns(new Subject<Unit>());
		return file.Object;
	}
}