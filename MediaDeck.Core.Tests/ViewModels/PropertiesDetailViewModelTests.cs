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
public sealed class PropertiesDetailViewModelTests : IDisposable {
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

		sut.BeginDescriptionEdit();
		sut.CommitDescriptionEdit("new");

		Mock.Get(files[0]).Verify(x => x.UpdateDescriptionAsync("new"), saved ? Times.Once() : Times.Never());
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

		SpinWait.SpinUntil(() => second.Rate == 5, TimeSpan.FromSeconds(10)).ShouldBeTrue();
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

	private static IMediaItemModel CreateFile(int rate, MediaType mediaType = MediaType.Image) {
		var file = new Mock<IMediaItemModel>();
		file.SetupProperty(x => x.Rate, rate);
		file.SetupGet(x => x.MediaType).Returns(mediaType);
		file.SetupGet(x => x.FilePath).Returns("C:\\test\\file.jpg");
		file.SetupGet(x => x.Description).Returns(string.Empty);
		file.SetupGet(x => x.Properties).Returns([]);
		file.SetupGet(x => x.Changed).Returns(new Subject<Unit>());
		return file.Object;
	}
}