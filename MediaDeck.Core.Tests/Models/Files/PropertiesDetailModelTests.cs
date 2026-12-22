using MediaDeck.Common.Objects;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces.MediaItemTypes.Models;
using MediaDeck.Core.Models.Files;
using MediaDeck.Core.Services.Database;
using Moq;
using R3;
using Shouldly;

namespace MediaDeck.Core.Tests.Models.Files;

/// <summary>
/// <see cref="PropertiesDetailModel"/> の単体テスト。
/// </summary>
public sealed class PropertiesDetailModelTests : IDisposable {
	private readonly SqliteTestDbFactory _dbFactory = new();
	private readonly PropertiesDetailModel _sut;

	public PropertiesDetailModelTests() {
		this._sut = new PropertiesDetailModel(new MediaItemRateEditor(this._dbFactory, new DatabaseWriteCoordinator()));
	}

	public void Dispose() {
		this._sut.Dispose();
		this._dbFactory.Dispose();
	}

	[Fact]
	public void Properties_IsInitiallyEmpty() {
		this._sut.Properties.Value.ShouldBeEmpty();
	}

	[Fact]
	public void Rate_DefaultIsZero() {
		this._sut.Rate.Value.ShouldBe(0);
	}

	[Fact]
	public void RepresentativeFilePath_DefaultIsEmpty() {
		this._sut.RepresentativeFilePath.Value.ShouldBeEmpty();
	}

	[Fact]
	public void Refresh_EmptyArray_ClearsProperties() {
		this._sut.Refresh([]);
		this._sut.Properties.Value.ShouldBeEmpty();
		this._sut.Rate.Value.ShouldBe(0);
		this._sut.UsageCount.Value.ShouldBe(0);
		this._sut.RepresentativeFilePath.Value.ShouldBeEmpty();
		this._sut.Description.Value.ShouldBeEmpty();
		this._sut.Metadata.Value.ShouldBeNull();
	}

	[Fact]
	public void Refresh_SingleFile_SetsProperties() {
		var fileMock = new Mock<IMediaItemModel>();
		fileMock.SetupGet(x => x.Rate).Returns(3);
		fileMock.SetupGet(x => x.UsageCount).Returns(10);
		fileMock.SetupGet(x => x.FilePath).Returns("C:\\test\\file.jpg");
		fileMock.SetupGet(x => x.Description).Returns("Test Description");
		fileMock.SetupGet(x => x.Properties).Returns([new TitleValuePair<string>("Title1", "Value1")]);
		fileMock.SetupGet(x => x.Metadata).Returns((MediaDeck.Composition.Tables.Metadata.MediaMetadata?)null);
		fileMock.SetupGet(x => x.Changed).Returns(new Subject<Unit>());

		this._sut.Refresh([fileMock.Object]);

		this._sut.Rate.Value.ShouldBe(3.0);
		this._sut.UsageCount.Value.ShouldBe(10);
		this._sut.RepresentativeFilePath.Value.ShouldBe("C:\\test\\file.jpg");
		this._sut.Description.Value.ShouldBe("Test Description");
		this._sut.Properties.Value.Length.ShouldBe(1);
		this._sut.Properties.Value[0].Title.ShouldBe("Title1");
		this._sut.Properties.Value[0].Values.ShouldNotBeNull();
	}

	[Fact]
	public void Refresh_MultipleFiles_AggregatesProperties() {
		var fileMock1 = new Mock<IMediaItemModel>();
		fileMock1.SetupGet(x => x.Rate).Returns(2);
		fileMock1.SetupGet(x => x.UsageCount).Returns(5);
		fileMock1.SetupGet(x => x.FilePath).Returns("C:\\test\\file1.jpg");
		fileMock1.SetupGet(x => x.Description).Returns("Desc1");
		fileMock1.SetupGet(x => x.Properties).Returns([new TitleValuePair<string>("Res", "1920x1080")]);
		fileMock1.SetupGet(x => x.Changed).Returns(new Subject<Unit>());

		var fileMock2 = new Mock<IMediaItemModel>();
		fileMock2.SetupGet(x => x.Rate).Returns(4);
		fileMock2.SetupGet(x => x.UsageCount).Returns(15);
		fileMock2.SetupGet(x => x.FilePath).Returns("C:\\test\\file2.jpg");
		fileMock2.SetupGet(x => x.Description).Returns("Desc2");
		fileMock2.SetupGet(x => x.Properties).Returns([new TitleValuePair<string>("Res", "1920x1080"), new TitleValuePair<string>("Author", "Alice")]);
		fileMock2.SetupGet(x => x.Changed).Returns(new Subject<Unit>());

		this._sut.Refresh([fileMock1.Object, fileMock2.Object]);

		this._sut.Rate.Value.ShouldBe(3.0);
		this._sut.UsageCount.Value.ShouldBe(10);
		this._sut.RepresentativeFilePath.Value.ShouldBe(string.Empty);
		this._sut.Description.Value.ShouldBe(string.Empty);

		var props = this._sut.Properties.Value;
		props.Length.ShouldBe(2);
		var resProp = props.First(x => x.Title == "Res");
		var resValues = resProp.Values.ToArray();
		resValues.Length.ShouldBe(1);
		resValues[0].Value.ShouldBe("1920x1080");
		resValues[0].Count.ShouldBe(2);

		var authorProp = props.First(x => x.Title == "Author");
		var authorValues = authorProp.Values.ToArray();
		authorValues.Length.ShouldBe(1);
		authorValues[0].Value.ShouldBe("Alice");
		authorValues[0].Count.ShouldBe(1);
	}

	/// <summary>
	/// 選択中のファイルの変更を受けて再計算すること、続けて届いた変更は 1 回にまとめることを検証します。
	/// </summary>
	[Fact]
	public void Refresh_SubscribesToFileChanged_AndAutoRefreshesOncePerBurst() {
		using var context = new ManualSynchronizationContext();
		var changedSubject = new Subject<Unit>();
		var currentRate = 2;
		var fileMock = new Mock<IMediaItemModel>();
		fileMock.SetupGet(x => x.Rate).Returns(() => currentRate);
		fileMock.SetupGet(x => x.UsageCount).Returns(1);
		fileMock.SetupGet(x => x.FilePath).Returns("C:\\test\\file.jpg");
		fileMock.SetupGet(x => x.Description).Returns("Desc");
		fileMock.SetupGet(x => x.Properties).Returns([new TitleValuePair<string>("Title1", "Value1")]);
		fileMock.SetupGet(x => x.Changed).Returns(changedSubject);

		this._sut.Refresh([fileMock.Object]);
		this._sut.Rate.Value.ShouldBe(2.0);
		var refreshCount = 0;
		using var subscription = this._sut.Properties.Skip(1).Subscribe(_ => refreshCount++);

		currentRate = 4;
		changedSubject.OnNext(Unit.Default);
		currentRate = 5;
		changedSubject.OnNext(Unit.Default);
		context.RunAll();

		this._sut.Rate.Value.ShouldBe(5.0);
		refreshCount.ShouldBe(1);
	}

	/// <summary>
	/// 再計算を後回しにしている間に選択が変わった場合、前の選択の内容で上書きしないことを検証します。
	/// </summary>
	[Fact]
	public void Refresh_SelectionChangedWhileWaiting_KeepsNewSelection() {
		using var context = new ManualSynchronizationContext();
		var (first, firstChanged) = CreateRatedFile(1);
		var (second, _) = CreateRatedFile(5);

		this._sut.Refresh([first]);
		firstChanged.OnNext(Unit.Default);
		this._sut.Refresh([second]);
		context.RunAll();

		this._sut.Rate.Value.ShouldBe(5.0);
	}

	[Fact]
	public async Task UpdateDescriptionAsync_DelegatesToFile() {
		var fileMock = new Mock<IMediaItemModel>();
		fileMock.Setup(x => x.UpdateDescriptionAsync("New Desc")).Returns(Task.CompletedTask);

		await this._sut.UpdateDescriptionAsync(fileMock.Object, "New Desc");

		fileMock.Verify(x => x.UpdateDescriptionAsync("New Desc"), Times.Once);
	}

	/// <summary>
	/// 評価の変更が、対象のファイルすべてに反映されることを検証します。
	/// </summary>
	[Fact]
	public async Task UpdateRateAsync_UpdatesAllFiles() {
		var (first, _) = CreateRatedFile(1);
		var (second, _) = CreateRatedFile(2);

		await this._sut.UpdateRateAsync([first, second], 4);

		first.Rate.ShouldBe(4);
		second.Rate.ShouldBe(4);
	}

	/// <summary>
	/// 評価を持ち、変更通知を発行できるファイルのモックを作成します。
	/// </summary>
	/// <param name="rate">評価</param>
	/// <returns>ファイルと、その変更通知</returns>
	private static (IMediaItemModel File, Subject<Unit> Changed) CreateRatedFile(int rate) {
		var changed = new Subject<Unit>();
		var file = new Mock<IMediaItemModel>();
		file.SetupProperty(x => x.Rate, rate);
		file.SetupGet(x => x.FilePath).Returns("C:\\test\\file.jpg");
		file.SetupGet(x => x.Description).Returns(string.Empty);
		file.SetupGet(x => x.Properties).Returns([]);
		file.SetupGet(x => x.Changed).Returns(changed);
		return (file.Object, changed);
	}

	/// <summary>
	/// 単一および複数選択時に読み込みエラー状態・件数・エラーメッセージが正しく反映されることを検証します。
	/// </summary>
	[Fact]
	public void Refresh_WithReadErrorFiles_UpdatesErrorStateProperties() {
		var errorFile1 = new Mock<IMediaItemModel>();
		errorFile1.SetupGet(x => x.FilePath).Returns("a.jpg");
		errorFile1.SetupGet(x => x.Description).Returns("");
		errorFile1.SetupGet(x => x.Properties).Returns([]);
		errorFile1.SetupGet(x => x.Changed).Returns(new Subject<Unit>());
		errorFile1.SetupGet(x => x.HealthStatus).Returns(FileHealthStatus.ReadError);
		errorFile1.SetupGet(x => x.ErrorMessage).Returns("Invalid header");

		var errorFile2 = new Mock<IMediaItemModel>();
		errorFile2.SetupGet(x => x.FilePath).Returns("b.jpg");
		errorFile2.SetupGet(x => x.Description).Returns("");
		errorFile2.SetupGet(x => x.Properties).Returns([]);
		errorFile2.SetupGet(x => x.Changed).Returns(new Subject<Unit>());
		errorFile2.SetupGet(x => x.HealthStatus).Returns(FileHealthStatus.ReadError);
		errorFile2.SetupGet(x => x.ErrorMessage).Returns("Corrupted");

		var normalFile = new Mock<IMediaItemModel>();
		normalFile.SetupGet(x => x.FilePath).Returns("c.jpg");
		normalFile.SetupGet(x => x.Description).Returns("");
		normalFile.SetupGet(x => x.Properties).Returns([]);
		normalFile.SetupGet(x => x.Changed).Returns(new Subject<Unit>());
		normalFile.SetupGet(x => x.HealthStatus).Returns(FileHealthStatus.Normal);

		this._sut.Refresh([errorFile1.Object]);
		this._sut.HasReadError.Value.ShouldBeTrue();
		this._sut.ReadErrorCount.Value.ShouldBe(1);
		this._sut.ErrorMessage.Value.ShouldBe("Invalid header");

		this._sut.Refresh([errorFile1.Object, errorFile2.Object, normalFile.Object]);
		this._sut.HasReadError.Value.ShouldBeTrue();
		this._sut.ReadErrorCount.Value.ShouldBe(2);
		this._sut.ErrorMessage.Value.ShouldBeEmpty();

		this._sut.Refresh([normalFile.Object]);
		this._sut.HasReadError.Value.ShouldBeFalse();
		this._sut.ReadErrorCount.Value.ShouldBe(0);
		this._sut.ErrorMessage.Value.ShouldBeEmpty();
	}
}