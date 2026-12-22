using MediaDeck.Common.Objects;
using MediaDeck.Composition.Database;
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
	/// 値のない項目を一覧から除き、末尾に選択中ファイルの使用回数を加えることを検証します。
	/// </summary>
	[Fact]
	public void Properties_ExcludesEmptyValues_AndAppendsUsageCount() {
		using var sut = this.CreateViewModel();

		sut.TargetFiles.Value = [CreateFile(12, "")];

		sut.Properties.Value.Select(x => (x.Title, x.RepresentativeValue.Value)).ShouldBe([
			("Size", "1 MB"),
			("Details_Property_UsageCount", "12")
		]);
		// 名前だけでは何の回数か分からない使用回数にだけ、説明を付ける
		sut.Properties.Value.Select(x => x.Description).ShouldBe([null, "Details_Property_UsageCount_ToolTip"]);
	}

	/// <summary>
	/// 複数選択時に、一部のファイルだけ値がない項目は残し、使用回数は平均を小数第 2 位までで表示することを検証します。
	/// </summary>
	[Fact]
	public void Properties_MultipleFiles_KeepsPartiallyEmptyValues_AndAveragesUsageCount() {
		using var sut = this.CreateViewModel();

		sut.TargetFiles.Value = [CreateFile(1, ""), CreateFile(1, "100x100"), CreateFile(2, "100x100")];

		sut.Properties.Value.Select(x => x.Title).ShouldBe(["Size", "Resolution", "Details_Property_UsageCount"]);
		sut.Properties.Value[1].HasMultipleValues.ShouldBeTrue();
		sut.Properties.Value[2].RepresentativeValue.Value.ShouldBe(1.33.ToString("0.##"));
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
		var first = CreateFile(0, "");
		var second = CreateFile(0, "");
		var third = CreateFile(0, "");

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
		return new PropertiesDetailViewModel(new PropertiesDetailModel(new MediaItemMetadataReader(this._dbFactory), rateEditor!, NullLogger<PropertiesDetailModel>.Instance), Mock.Of<IClipboardService>(), null!, stringProvider.Object);
	}

	private static IMediaItemModel CreateFile(int usageCount, string resolution) {
		var file = new Mock<IMediaItemModel>();
		file.SetupProperty(x => x.Rate, 0);
		file.SetupGet(x => x.UsageCount).Returns(usageCount);
		file.SetupGet(x => x.FilePath).Returns("C:\\test\\file.jpg");
		file.SetupGet(x => x.Description).Returns(string.Empty);
		file.SetupGet(x => x.Properties).Returns([
			new TitleValuePair<string>("Size", "1 MB"),
			new TitleValuePair<string>("Resolution", resolution)
		]);
		file.SetupGet(x => x.Changed).Returns(new Subject<Unit>());
		return file.Object;
	}
}