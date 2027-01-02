using MediaDeck.Composition.Interfaces.Services;
using MediaDeck.Composition.Interfaces.Tags;
using MediaDeck.Composition.Objects;
using MediaDeck.Composition.Tables;
using MediaDeck.Core.Models.Tags;
using MediaDeck.Core.Services.AnnotationImport;
using MediaDeck.Core.Services.Database;
using MediaDeck.Core.Tests.Services.AnnotationImport;
using MediaDeck.ViewModels.Tools;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using R3;
using Shouldly;

namespace MediaDeck.Core.Tests.ViewModels.Tools;

/// <summary>
/// <see cref="AnnotationImportViewModel"/> の単体テスト。
/// </summary>
[Collection(FileNotificationsCollection.Name)]
public sealed class AnnotationImportViewModelTests : IAsyncLifetime {
	private readonly SqliteTestDbFactory _dbFactory = new();
	private readonly DatabaseWriteCoordinator _writeCoordinator = new();
	private readonly StubAnnotationReader _reader = new();
	private readonly Mock<IAppNotificationService> _notification = new();
	private readonly TagsManager _tagsManager;
	private readonly AnnotationImportViewModel _sut;

	/// <summary>
	/// テスト対象と、テスト用のデータベースを初期化します。
	/// </summary>
	public AnnotationImportViewModelTests() {
		this._tagsManager = new TagsManager(this._dbFactory, new TagModelFactory(), this._writeCoordinator);
		this._sut = new AnnotationImportViewModel(
			new AnnotationImportService(this._dbFactory, this._writeCoordinator, this._tagsManager, this._reader, NullLogger<AnnotationImportService>.Instance),
			new AnnotationImportSelectionViewModel(this._tagsManager, Mock.Of<IFilePathService>(), new StubStringProvider()),
			this._notification.Object,
			new StubStringProvider(),
			NullLogger<AnnotationImportViewModel>.Instance);
	}

	/// <inheritdoc />
	public async Task InitializeAsync() {
		await this._tagsManager.InitializeAsync();
		await TestMediaItems.SeedAsync(this._dbFactory, TestMediaItems.Create(1), TestMediaItems.Create(2), TestMediaItems.Create(3));
	}

	/// <inheritdoc />
	public Task DisposeAsync() {
		this._sut.Dispose();
		this._tagsManager.Dispose();
		this._writeCoordinator.Dispose();
		this._dbFactory.Dispose();
		return Task.CompletedTask;
	}

	/// <summary>
	/// ライブラリ全体を対象にした場合は、ボタンを押すまで調べず、取り込みもできないことを検証します。
	/// </summary>
	[Fact]
	public void Initialize_WholeLibrary_WaitsForScan() {
		this._sut.Initialize(null);

		this._sut.TargetText.Value.ShouldBe("AnnotationImport_TargetAll");
		this._sut.IsScanning.Value.ShouldBeFalse();
		this._sut.ScanCommand.CanExecute().ShouldBeTrue();
		this._sut.CancelCommand.CanExecute().ShouldBeFalse();
		this._sut.ImportCommand.CanExecute().ShouldBeFalse();
		this._reader.ReadCount.ShouldBe(0);
	}

	/// <summary>
	/// ファイルを選んで開くとすぐに調べ、取り込むものを選んだ状態で表示し、取り込むと結果を伝えることを検証します。
	/// </summary>
	[Fact]
	public async Task Initialize_SelectedFiles_ScansAndImports() {
		await this._tagsManager.CreateTagImmediatelyAsync(null, "猫", null, string.Empty, []);
		this._reader.Set(1, 4, "猫");
		this._reader.Set(2, null, "場所>東京");
		this._reader.Set(3, 5);

		await this.ScanAsync([1, 2]);

		this._sut.TargetText.Value.ShouldBe("AnnotationImport_TargetSelected");
		this._sut.SummaryText.Value.ShouldBe("AnnotationImport_ScanSummary");
		this._reader.ReadCount.ShouldBe(2);
		this._sut.HasPreview.Value.ShouldBeTrue();
		this._sut.Selection.Files.Value.Select(x => x.ToString()).ShouldBe(["1.jpg, ★★★★  猫", "2.jpg, 東京"]);
		// 「場所」も一緒に作る
		this._sut.Selection.Summary.Value.ShouldBe(new AnnotationImportSummary(1, 2, 2));

		this._sut.ImportCommand.Execute(Unit.Default);
		await WaitUntilAsync(() => this._sut.SuccessMessage.Value.Length > 0 && !this._sut.IsImporting.Value);

		this._sut.SuccessMessage.Value.ShouldBe("AnnotationImport_Completed");
		this._sut.ErrorMessage.Value.ShouldBeEmpty();
		// 同じ内容をもう一度取り込めないように、調べ直すまで前の結果は出さない
		(this._sut.HasPreview.Value, this._sut.Selection.Files.Value.Count, this._sut.ImportCommand.CanExecute()).ShouldBe((false, 0, false));
		(await this.GetRatesAsync()).ShouldBe([4, 0, 0]);
		this._tagsManager.Tags.Select(x => x.TagName).ShouldBe(["猫", "場所", "東京"], ignoreOrder: true);
		this._notification.Verify(x => x.Notify(It.IsAny<AppNotification>()), Times.Never);
	}

	/// <summary>
	/// ファイルごとに選んだものだけを取り込み、何も選んでいない場合は取り込めないことを検証します。
	/// </summary>
	[Fact]
	public async Task Import_AddsOnlySelected() {
		var first = await this.CreateTagAsync("ネコ", "cat");
		var second = await this.CreateTagAsync("猫", "cat");
		this._reader.Set(1, 4, "cat");
		this._reader.Set(2, 5, "cat");
		await this.ScanAsync([1, 2]);
		var files = this._sut.Selection.Files.Value;
		foreach (var file in files) {
			this._sut.Selection.SelectedFiles.Value = [file];
			this._sut.Selection.SelectNothingCommand.Execute(Unit.Default);
		}
		this._sut.ImportCommand.CanExecute().ShouldBeFalse();

		this._sut.Selection.SelectedFiles.Value = [files[0]];
		this.FindOption("★★★★").IsSelected.Value = true;
		this._sut.ImportCommand.CanExecute().ShouldBeTrue();
		this._sut.Selection.SelectedFiles.Value = [files[1]];
		this.FindOption("猫").IsSelected.Value = true;
		this._sut.ImportCommand.Execute(Unit.Default);
		this._sut.CanSelect.Value.ShouldBeFalse();
		await WaitUntilAsync(() => this._sut.SuccessMessage.Value.Length > 0 && !this._sut.IsImporting.Value);

		(await this.GetRatesAsync()).ShouldBe([4, 0, 0]);
		(first.UsageCount.Value, second.UsageCount.Value).ShouldBe((0, 1));
		this._sut.CanSelect.Value.ShouldBeTrue();
	}

	/// <summary>
	/// 取り込めるものがない場合と、読めなかったファイルがある場合に、そのことを伝えることを検証します。
	/// </summary>
	[Fact]
	public async Task Scan_NothingFound_ReportsSummary() {
		this._reader.SetFailure(1);

		await this.ScanAsync([1, 2]);

		this._sut.SummaryText.Value.Split(Environment.NewLine).ShouldBe(["AnnotationImport_ScanSummary", "AnnotationImport_ScanFailed", "AnnotationImport_Nothing"]);
		this._sut.HasPreview.Value.ShouldBeFalse();
		this._sut.ImportCommand.CanExecute().ShouldBeFalse();
		this._sut.ScanCommand.CanExecute().ShouldBeTrue();
	}

	/// <summary>
	/// 中止すると、調べる前の表示に戻り、もう一度調べられることを検証します。
	/// </summary>
	[Fact]
	public async Task CancelCommand_StopsScan() {
		this._reader.Set(1, 4);
		using var reading = new ManualResetEventSlim();
		using var gate = new ManualResetEventSlim();
		this._reader.OnRead = () => {
			reading.Set();
			gate.Wait(TestTimeouts.Wait);
		};
		this._sut.Initialize([1, 2]);
		reading.Wait(TestTimeouts.Wait).ShouldBeTrue();
		(this._sut.IsScanning.Value, this._sut.ScanCommand.CanExecute()).ShouldBe((true, false));

		this._sut.CancelCommand.Execute(Unit.Default);
		gate.Set();
		await WaitUntilAsync(() => !this._sut.IsScanning.Value);

		this._reader.ReadCount.ShouldBe(1);
		(this._sut.SummaryText.Value, this._sut.ErrorMessage.Value, this._sut.HasPreview.Value).ShouldBe((string.Empty, string.Empty, false));

		this._sut.ScanCommand.Execute(Unit.Default);
		await WaitUntilAsync(() => this._sut.HasPreview.Value && !this._sut.IsScanning.Value);
		this._sut.Selection.Summary.Value.RatedFileCount.ShouldBe(1);
	}

	/// <summary>
	/// 調べている途中に別のファイルを対象にすると、前の対象の結果は出さず、新しい対象の結果だけを出すことを検証します。
	/// </summary>
	[Fact]
	public async Task Initialize_WhileScanning_ShowsOnlyNewTarget() {
		this._reader.Set(1, 4);
		this._reader.Set(2, 4, "2 のタグ");
		using var reading = new ManualResetEventSlim();
		using var gate = new ManualResetEventSlim();
		this._reader.OnRead = () => {
			reading.Set();
			gate.Wait(TestTimeouts.Wait);
		};
		this._sut.Initialize([1]);
		reading.Wait(TestTimeouts.Wait).ShouldBeTrue();

		this._sut.Initialize([2]);
		gate.Set();
		await WaitUntilAsync(() => this._sut.HasPreview.Value && !this._sut.IsScanning.Value);

		this._sut.Selection.Files.Value.ShouldHaveSingleItem().ToString().ShouldBe("2.jpg, ★★★★  2 のタグ");
		this._sut.ErrorMessage.Value.ShouldBeEmpty();
	}

	/// <summary>
	/// 調べるのに失敗した場合に、エラーを伝えて、もう一度調べられることを検証します。
	/// </summary>
	[Fact]
	public async Task Scan_Failed_ShowsError() {
		await using (var db = await this._dbFactory.CreateDbContextAsync()) {
			await db.Database.ExecuteSqlRawAsync("ALTER TABLE MediaItems RENAME TO MediaItemsBackup");
		}

		this._sut.Initialize([1]);
		await WaitUntilAsync(() => this._sut.ErrorMessage.Value.Length > 0 && !this._sut.IsScanning.Value);

		this._sut.ErrorMessage.Value.ShouldBe("AnnotationImport_ScanError");
		this._sut.ScanCommand.CanExecute().ShouldBeTrue();
	}

	/// <summary>
	/// 取り込みに失敗した場合に、エラーを伝えて、もう一度調べられることを検証します。
	/// </summary>
	[Fact]
	public async Task Import_Failed_ShowsError() {
		this._reader.Set(1, 4);
		await this.ScanAsync([1]);
		await this.FailRateUpdateAsync();

		this._sut.ImportCommand.Execute(Unit.Default);
		await WaitUntilAsync(() => this._sut.ErrorMessage.Value.Length > 0 && !this._sut.IsImporting.Value);

		this._sut.ErrorMessage.Value.ShouldBe("AnnotationImport_ImportError");
		this._sut.SuccessMessage.Value.ShouldBeEmpty();
		this._sut.ScanCommand.CanExecute().ShouldBeTrue();
		(await this.GetRatesAsync()).ShouldBe([0, 0, 0]);
	}

	/// <summary>
	/// 取り込んでいる途中は対象を変えず、画面が閉じられても最後まで取り込んで、結果を通知で伝えることを検証します。
	/// </summary>
	/// <param name="isFailed">取り込みに失敗する場合は <c>true</c></param>
	/// <param name="expectedMessage">通知するメッセージ</param>
	/// <param name="expectedSeverity">通知の重要度</param>
	[Theory]
	[InlineData(false, "AnnotationImport_Completed", NotificationSeverity.Success)]
	[InlineData(true, "AnnotationImport_ImportError", NotificationSeverity.Error)]
	public async Task Import_DisposedWhileImporting_NotifiesResult(bool isFailed, string expectedMessage, NotificationSeverity expectedSeverity) {
		this._reader.Set(1, 4);
		await this.ScanAsync([1]);
		if (isFailed) {
			await this.FailRateUpdateAsync();
		}
		var notified = new TaskCompletionSource<AppNotification>(TaskCreationOptions.RunContinuationsAsynchronously);
		this._notification.Setup(x => x.Notify(It.IsAny<AppNotification>())).Callback<AppNotification>(notified.SetResult);
		// 先に始めた書き込みが終わるまで、取り込みは始まらない
		var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
		var blocking = this._writeCoordinator.ExecuteAsync(_ => gate.Task);

		this._sut.ImportCommand.Execute(Unit.Default);
		this._sut.IsImporting.Value.ShouldBeTrue();
		(this._sut.ScanCommand.CanExecute(), this._sut.ImportCommand.CanExecute()).ShouldBe((false, false));
		this._sut.Initialize(null);
		this._sut.TargetText.Value.ShouldBe("AnnotationImport_TargetSelected");
		this._sut.Dispose();
		gate.SetResult();
		await blocking;

		var notification = await notified.Task.WaitAsync(TestTimeouts.Wait);
		(notification.Message, notification.Severity).ShouldBe((expectedMessage, expectedSeverity));
		(await this.GetRatesAsync())[0].ShouldBe(isFailed ? 0 : 4);
	}

	/// <summary>
	/// 対象のファイルを調べ終わるまで待ちます。
	/// </summary>
	/// <param name="ids">対象のファイルの ID</param>
	private async Task ScanAsync(long[] ids) {
		this._sut.Initialize(ids);
		await WaitUntilAsync(() => this._sut.SummaryText.Value.Length > 0 && !this._sut.IsScanning.Value);
	}

	/// <summary>
	/// タグを作ります。
	/// </summary>
	/// <param name="name">タグ名</param>
	/// <param name="alias">エイリアス</param>
	/// <returns>作ったタグ</returns>
	private async Task<ITagModel> CreateTagAsync(string name, string? alias = null) {
		ITagAliasModel[] aliases = alias is null ? [] : [new TagAliasModel(new TagAlias { Alias = alias })];
		return (await this._tagsManager.CreateTagImmediatelyAsync(null, name, null, string.Empty, aliases)).ShouldNotBeNull();
	}

	/// <summary>
	/// 表示から、付ける評価かタグの行を取得します。
	/// </summary>
	/// <param name="title">評価かタグの表示</param>
	/// <returns>行</returns>
	private AnnotationImportOptionViewModel FindOption(string title) {
		return this._sut.Selection.Options.Value.OfType<AnnotationImportOptionViewModel>().Single(x => x.Title == title);
	}

	/// <summary>
	/// 評価の保存に失敗するようにします。
	/// </summary>
	private async Task FailRateUpdateAsync() {
		await using var db = await this._dbFactory.CreateDbContextAsync();
		await db.Database.ExecuteSqlRawAsync("CREATE TRIGGER FailRateUpdate BEFORE UPDATE ON MediaItems BEGIN SELECT RAISE(ABORT, 'failed'); END");
	}

	/// <summary>
	/// 保存されている評価を、ファイルの ID 順に取得します。
	/// </summary>
	/// <returns>評価</returns>
	private async Task<int[]> GetRatesAsync() {
		await using var db = await this._dbFactory.CreateDbContextAsync();
		return await db.MediaItems.OrderBy(x => x.MediaItemId).Select(x => x.Rate).ToArrayAsync();
	}

	/// <summary>
	/// 条件を満たすまで待ちます。
	/// </summary>
	/// <param name="condition">条件</param>
	private static async Task WaitUntilAsync(Func<bool> condition) {
		using var timeout = new CancellationTokenSource(TestTimeouts.Wait);
		while (!condition()) {
			await Task.Delay(10, timeout.Token);
		}
	}
}