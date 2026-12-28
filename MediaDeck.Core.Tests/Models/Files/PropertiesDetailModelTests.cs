using MediaDeck.Common.Objects;
using MediaDeck.Composition.Database;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces.MediaItemTypes.Models;
using MediaDeck.Composition.Tables;
using MediaDeck.Composition.Tables.Metadata;
using MediaDeck.Core.Models.Files;
using MediaDeck.Core.Models.NotificationDispatcher;
using MediaDeck.Core.Services.Database;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using R3;
using Shouldly;

namespace MediaDeck.Core.Tests.Models.Files;

/// <summary>
/// <see cref="PropertiesDetailModel"/> の単体テスト。
/// </summary>
[Collection(FileNotificationsCollection.Name)]
public sealed class PropertiesDetailModelTests : IDisposable {
	private readonly SqliteTestDbFactory _dbFactory = new();
	private readonly PropertiesDetailModel _sut;

	public PropertiesDetailModelTests() {
		this._sut = this.CreateModel(this._dbFactory);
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
		this._sut.RateSummary.Value.Average.ShouldBe(0);
	}

	[Fact]
	public void RepresentativeFilePath_DefaultIsEmpty() {
		this._sut.RepresentativeFilePath.Value.ShouldBeEmpty();
	}

	[Fact]
	public void Refresh_EmptyArray_ClearsProperties() {
		this._sut.Refresh([]);
		this._sut.Properties.Value.ShouldBeEmpty();
		this._sut.RateSummary.Value.Average.ShouldBe(0);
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
		fileMock.SetupGet(x => x.Changed).Returns(new Subject<Unit>());

		this._sut.Refresh([fileMock.Object]);

		this._sut.RateSummary.Value.Average.ShouldBe(3.0);
		this._sut.RepresentativeFilePath.Value.ShouldBe("C:\\test\\file.jpg");
		this._sut.Description.Value.ShouldBe("Test Description");
		this._sut.Properties.Value.Length.ShouldBe(2);
		this._sut.Properties.Value[0].Title.ShouldBe("Title1");
		this._sut.Properties.Value[0].Text.ShouldBe("Value1");
		this._sut.Properties.Value[1].Text.ShouldBe("10");
	}

	[Fact]
	public void Refresh_MultipleFiles_SummarizesProperties() {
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

		this._sut.RateSummary.Value.Average.ShouldBe(3.0);
		this._sut.RepresentativeFilePath.Value.ShouldBe(string.Empty);
		this._sut.Description.Value.ShouldBe(string.Empty);

		this._sut.Properties.Value.Select(x => x.Title).ShouldContain("Details_Property_FileSize");
	}

	/// <summary>
	/// 未評価のファイルを平均に含めず、件数として数えることを検証します。
	/// </summary>
	[Theory]
	[InlineData(new[] { 5, -1 }, 5.0, 1, true)]
	[InlineData(new[] { 2, 4 }, 3.0, 0, true)]
	[InlineData(new[] { 4, 4 }, 4.0, 0, false)]
	[InlineData(new[] { -1, 0 }, -1.0, 2, false)]
	public void Refresh_SummarizesRatesExcludingUnrated(int[] rates, double average, int unratedCount, bool isMixed) {
		this._sut.Refresh([.. rates.Select(x => CreateRatedFile(x).File)]);

		this._sut.RateSummary.Value.ShouldBe(new MediaItemRateSummary(average, unratedCount, isMixed));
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
		this._sut.RateSummary.Value.Average.ShouldBe(2.0);
		var refreshCount = 0;
		using var subscription = this._sut.Properties.Skip(1).Subscribe(_ => refreshCount++);

		currentRate = 4;
		changedSubject.OnNext(Unit.Default);
		currentRate = 5;
		changedSubject.OnNext(Unit.Default);
		context.RunAll();

		this._sut.RateSummary.Value.Average.ShouldBe(5.0);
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

		this._sut.RateSummary.Value.Average.ShouldBe(5.0);
	}

	/// <summary>
	/// 1 件だけ選択したときにメタデータを読み込み、複数選択や選択なしでは空にすることを検証します。
	/// </summary>
	[Fact]
	public async Task Refresh_LoadsMetadataOnlyForSingleSelection() {
		await this.AddItemsAsync(1, 2);
		var (first, _) = CreateFile(1);
		var (second, _) = CreateFile(2);

		this._sut.Refresh([first]);
		WaitUntil(() => this.ShownMetadata == "Name=1");

		this._sut.Refresh([second]);
		WaitUntil(() => this.ShownMetadata == "Name=2");

		this._sut.Refresh([first, second]);
		this._sut.Metadata.Value.ShouldBeNull();
	}

	/// <summary>
	/// 前の選択の読み込みがあとから終わっても、現在の選択のメタデータを上書きしないことを検証します。
	/// </summary>
	[Fact]
	public async Task Refresh_SlowPreviousLoad_DoesNotOverwriteCurrentSelection() {
		await this.AddItemsAsync(1, 2);
		var firstLoad = new TaskCompletionSource<MediaDeckDbContext>(TaskCreationOptions.RunContinuationsAsynchronously);
		var firstLoadStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
		var dbFactory = new Mock<IDbContextFactory<MediaDeckDbContext>>();
		dbFactory.SetupSequence(x => x.CreateDbContextAsync(It.IsAny<CancellationToken>()))
			.Returns(() => {
				firstLoadStarted.SetResult();
				return firstLoad.Task;
			})
			.Returns(() => this._dbFactory.CreateDbContextAsync());
		using var sut = this.CreateModel(dbFactory.Object);
		var shown = new List<string?>();
		using var subscription = sut.Metadata.Skip(1).Subscribe(x => shown.Add(x?.Entries.Single().Value));

		sut.Refresh([CreateFile(1).File]);
		// Invocations には戻り値が決まる前に記録されるため、記録を待つだけでは、終わらない 1 つ目の戻り値が 2 回目の読み込みに渡ることがある
		await firstLoadStarted.Task.WaitAsync(TestTimeouts.Wait);
		sut.Refresh([CreateFile(2).File]);
		WaitUntil(() => shown.Count > 0);
		firstLoad.SetResult(await this._dbFactory.CreateDbContextAsync());
		await Task.Delay(100);

		shown.ShouldBe(["2"]);
	}

	/// <summary>
	/// ファイルの変更で読み直しても、内容が同じ間は表示を作り直さず、内容が変われば反映することを検証します。
	/// </summary>
	[Fact]
	public void Refresh_FileChanged_UpdatesMetadataOnlyWhenContentDiffers() {
		using (var db = this._dbFactory.CreateDbContext()) {
			db.MediaItems.Add(CreateItem(1));
			db.SaveChanges();
		}
		var (file, changed) = CreateFile(1);
		var shown = new List<string?>();
		using var subscription = this._sut.Metadata.Skip(1).Subscribe(x => shown.Add(x?.Entries.Single().Value));
		// 変更の通知と、通知を受けた読み直しは、アプリではどちらも UI スレッドで動く。別々のスレッドで動かすと、読み直しの途中に届いた通知が失われることがある
		using var context = new ManualSynchronizationContext();
		this._sut.Refresh([file]);
		PumpUntil(() => shown.Count > 0, TestTimeouts.Wait).ShouldBeTrue();

		changed.OnNext(Unit.Default);
		PumpUntil(() => shown.Count > 1, TimeSpan.FromMilliseconds(100)).ShouldBeFalse();
		shown.ShouldBe(["1"]);

		using (var db = this._dbFactory.CreateDbContext()) {
			db.MediaItems.Single().Metadata = new MediaMetadata { Entries = [new() { Key = "Name", Value = "changed" }] };
			db.SaveChanges();
		}
		changed.OnNext(Unit.Default);

		PumpUntil(() => shown.Count > 1, TestTimeouts.Wait).ShouldBeTrue();
		shown.ShouldBe(["1", "changed"]);

		bool PumpUntil(Func<bool> condition, TimeSpan timeout) {
			return SpinWait.SpinUntil(() => {
				context.RunAll();
				return condition();
			}, timeout);
		}
	}

	/// <summary>
	/// 読み込みに失敗した場合は、前に選択していたファイルのメタデータを残さないことを検証します。
	/// </summary>
	[Fact]
	public async Task Refresh_LoadFails_ClearsPreviousMetadata() {
		await this.AddItemsAsync(1, 2);
		var dbFactory = new Mock<IDbContextFactory<MediaDeckDbContext>>();
		dbFactory.SetupSequence(x => x.CreateDbContextAsync(It.IsAny<CancellationToken>()))
			.Returns(() => this._dbFactory.CreateDbContextAsync())
			.ThrowsAsync(new IOException("disk error"));
		using var sut = this.CreateModel(dbFactory.Object);

		sut.Refresh([CreateFile(1).File]);
		WaitUntil(() => sut.Metadata.Value is not null);
		sut.Refresh([CreateFile(2).File]);

		WaitUntil(() => sut.Metadata.Value is null);
	}

	/// <summary>
	/// テスト対象のモデルを作成します。
	/// </summary>
	/// <param name="metadataDbFactory">メタデータの読み込みに使うデータベースコンテキストファクトリー</param>
	/// <returns>テスト対象のモデル</returns>
	private PropertiesDetailModel CreateModel(IDbContextFactory<MediaDeckDbContext> metadataDbFactory) {
		return new PropertiesDetailModel(
			new MediaItemMetadataReader(metadataDbFactory),
			new MediaItemRateEditor(this._dbFactory, new DatabaseWriteCoordinator()),
			new FilePropertyListBuilder(new StubStringProvider()),
			NullLogger<PropertiesDetailModel>.Instance);
	}

	/// <summary>
	/// 表示中のメタデータの先頭の項目を「キー=値」の形で取得します。
	/// </summary>
	private string? ShownMetadata {
		get {
			return this._sut.Metadata.Value?.Entries.Select(x => $"{x.Key}={x.Value}").FirstOrDefault();
		}
	}

	/// <summary>
	/// 条件を満たすまで待ちます。満たさないまま時間切れになった場合はテストを失敗させます。
	/// </summary>
	/// <param name="condition">待つ条件</param>
	private static void WaitUntil(Func<bool> condition) {
		SpinWait.SpinUntil(condition, TestTimeouts.Wait).ShouldBeTrue();
	}

	/// <summary>
	/// 変更通知を発行できるファイルのモックを作成します。
	/// </summary>
	/// <param name="id">メディアアイテムの ID</param>
	/// <returns>ファイルと、その変更通知</returns>
	private static (IMediaItemModel File, Subject<Unit> Changed) CreateFile(long id) {
		var changed = new Subject<Unit>();
		var file = new Mock<IMediaItemModel>();
		file.SetupGet(x => x.Id).Returns(id);
		file.SetupGet(x => x.FilePath).Returns($"/photos/{id}.jpg");
		file.SetupGet(x => x.Description).Returns(string.Empty);
		file.SetupGet(x => x.Properties).Returns([]);
		file.SetupGet(x => x.Changed).Returns(changed);
		return (file.Object, changed);
	}

	/// <summary>
	/// 「Name=ID」のメタデータを持つメディアアイテムを DB へ追加します。
	/// </summary>
	/// <param name="ids">追加する ID</param>
	private async Task AddItemsAsync(params long[] ids) {
		await using var db = await this._dbFactory.CreateDbContextAsync();
		db.MediaItems.AddRange(ids.Select(CreateItem));
		await db.SaveChangesAsync();
	}

	/// <summary>
	/// 「Name=ID」のメタデータを持つメディアアイテムを作成します。
	/// </summary>
	/// <param name="id">メディアアイテムの ID</param>
	/// <returns>DB へ追加する前のメディアアイテム</returns>
	private static MediaItem CreateItem(long id) {
		return new MediaItem {
			MediaItemId = id,
			MediaType = MediaType.Image,
			DirectoryPath = "/photos",
			FilePath = $"/photos/{id}.jpg",
			Description = string.Empty,
			IsUnderFolderGroup = false,
			Metadata = new MediaMetadata { Entries = [new() { Key = "Name", Value = id.ToString() }] }
		};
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
		file.SetupProperty(x => x.IsFavorite);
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

	/// <summary>
	/// 複数選択時は個別ファイルの変更通知を購読せず、再集計されないことを検証します。
	/// </summary>
	[Fact]
	public void Refresh_MultipleFiles_IgnoresIndividualChangedNotifications() {
		var (first, firstChanged) = CreateRatedFile(2);
		var (second, secondChanged) = CreateRatedFile(4);
		this._sut.Refresh([first, second]);
		var propertiesUpdates = 0;
		var rateUpdates = 0;
		using var propSub = this._sut.Properties.Skip(1).Subscribe(_ => propertiesUpdates++);
		using var rateSub = this._sut.RateSummary.Skip(1).Subscribe(_ => rateUpdates++);

		first.Rate = 5;
		firstChanged.OnNext(Unit.Default);
		second.Rate = 5;
		secondChanged.OnNext(Unit.Default);

		propertiesUpdates.ShouldBe(0);
		rateUpdates.ShouldBe(0);
		this._sut.RateSummary.Value.Average.ShouldBe(3.0);
	}

	/// <summary>
	/// 複数選択時に評価変更のまとまり通知が選択中ファイルと重なる場合のみ評価の要約を更新し、
	/// プロパティ一覧の配列は再構築しないことを検証します。
	/// </summary>
	[Fact]
	public void RatesUpdated_MultipleFiles_UpdatesOnlyRateSummaryWhenOverlapping() {
		var (first, _) = CreateRatedFile(2);
		var (second, _) = CreateRatedFile(4);
		var (other, _) = CreateRatedFile(1);
		this._sut.Refresh([first, second]);
		var initialProperties = this._sut.Properties.Value;
		var propertiesUpdates = 0;
		var rateUpdates = 0;
		using var propSub = this._sut.Properties.Skip(1).Subscribe(_ => propertiesUpdates++);
		using var rateSub = this._sut.RateSummary.Skip(1).Subscribe(_ => rateUpdates++);

		other.Rate = 5;
		FileNotifications.RatesUpdated.OnNext([other]);
		rateUpdates.ShouldBe(0);
		this._sut.RateSummary.Value.Average.ShouldBe(3.0);

		first.Rate = 4;
		FileNotifications.RatesUpdated.OnNext([first]);
		rateUpdates.ShouldBe(1);
		propertiesUpdates.ShouldBe(0);
		this._sut.Properties.Value.ShouldBeSameAs(initialProperties);
		this._sut.RateSummary.Value.Average.ShouldBe(4.0);
	}

	/// <summary>
	/// 複数選択時に、お気に入りのまとまり通知が選択中のファイルと重なる場合だけ、お気に入りの集計だけを更新することを検証します。
	/// </summary>
	[Fact]
	public void FavoritesUpdated_MultipleFiles_UpdatesOnlyFavoriteSummaryWhenOverlapping() {
		var (first, _) = CreateRatedFile(2);
		var (second, _) = CreateRatedFile(4);
		var (other, _) = CreateRatedFile(1);
		this._sut.Refresh([first, second]);
		this._sut.FavoriteSummary.Value.ShouldBe(new MediaItemFavoriteSummary(0, 2));
		var otherUpdates = 0;
		using var propSub = this._sut.Properties.Skip(1).Subscribe(_ => otherUpdates++);
		using var rateSub = this._sut.RateSummary.Skip(1).Subscribe(_ => otherUpdates++);

		other.IsFavorite = true;
		FileNotifications.FavoritesUpdated.OnNext([other]);
		this._sut.FavoriteSummary.Value.ShouldBe(new MediaItemFavoriteSummary(0, 2));

		first.IsFavorite = true;
		FileNotifications.FavoritesUpdated.OnNext([first, other]);
		this._sut.FavoriteSummary.Value.ShouldBe(new MediaItemFavoriteSummary(1, 2));
		otherUpdates.ShouldBe(0);
	}

	/// <summary>
	/// 単一選択時にサムネイル変更通知だけでは再集計せず、変更通知が複数回届いても再購読しないことを検証します。
	/// </summary>
	[Fact]
	public void Refresh_SingleFile_IgnoresThumbnailChangedAndDoesNotResubscribeOnChanged() {
		using var context = new ManualSynchronizationContext();
		var subscribeCount = 0;
		var changedSubject = new Subject<Unit>();
		var thumbnailChanged = new Subject<Unit>();
		var countingChanged = Observable.Create<Unit>(observer => {
			subscribeCount++;
			return changedSubject.Subscribe(observer.OnNext, observer.OnErrorResume, observer.OnCompleted);
		});
		var file = new Mock<IMediaItemModel>();
		file.SetupProperty(x => x.Rate, 2);
		file.SetupGet(x => x.FilePath).Returns(Path.Combine("photos", "single.jpg"));
		file.SetupGet(x => x.Description).Returns(string.Empty);
		file.SetupGet(x => x.Properties).Returns([]);
		file.SetupGet(x => x.Changed).Returns(countingChanged);
		file.SetupGet(x => x.ThumbnailChanged).Returns(thumbnailChanged);

		this._sut.Refresh([file.Object]);
		subscribeCount.ShouldBe(1);
		var propertiesUpdates = 0;
		using var propSub = this._sut.Properties.Skip(1).Subscribe(_ => propertiesUpdates++);

		thumbnailChanged.OnNext(Unit.Default);
		context.RunAll();
		propertiesUpdates.ShouldBe(0);

		file.Object.Rate = 5;
		changedSubject.OnNext(Unit.Default);
		context.RunAll();
		changedSubject.OnNext(Unit.Default);
		context.RunAll();

		this._sut.RateSummary.Value.Average.ShouldBe(5.0);
		propertiesUpdates.ShouldBe(2);
		subscribeCount.ShouldBe(1);
	}
}