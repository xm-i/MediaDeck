using MediaDeck.Common.Objects;
using MediaDeck.Composition.Interfaces;
using MediaDeck.Composition.Interfaces.MediaItemTypes.Models;
using MediaDeck.Composition.Interfaces.Services;
using MediaDeck.Core.Models.Files;
using MediaDeck.ViewModels.Panes.DetailPanes;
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

	private PropertiesDetailViewModel CreateViewModel() {
		var stringProvider = new Mock<IStringProvider>();
		stringProvider.Setup(x => x.GetString(It.IsAny<string>())).Returns((string key) => key);
		return new PropertiesDetailViewModel(new PropertiesDetailModel(new MediaItemMetadataReader(this._dbFactory), NullLogger<PropertiesDetailModel>.Instance), Mock.Of<IClipboardService>(), null!, stringProvider.Object);
	}

	private static IMediaItemModel CreateFile(int usageCount, string resolution) {
		var file = new Mock<IMediaItemModel>();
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