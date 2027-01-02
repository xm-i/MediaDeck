using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces.Tags;
using MediaDeck.Composition.Objects;
using MediaDeck.Composition.Tables;
using MediaDeck.Core.Models.NotificationDispatcher;
using MediaDeck.Core.Models.Tags;
using MediaDeck.Core.Services.AnnotationImport;
using MediaDeck.Core.Services.Database;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using R3;
using Shouldly;

namespace MediaDeck.Core.Tests.Services.AnnotationImport;

/// <summary>
/// <see cref="AnnotationImportService"/> の単体テスト。
/// </summary>
[Collection(FileNotificationsCollection.Name)]
public sealed class AnnotationImportServiceTests : IAsyncLifetime {
	private readonly SqliteTestDbFactory _dbFactory = new();
	private readonly DatabaseWriteCoordinator _writeCoordinator = new();
	private readonly StubAnnotationReader _reader = new();
	private readonly TagsManager _tagsManager;
	private readonly AnnotationImportService _sut;

	/// <summary>
	/// テスト対象と、テスト用のデータベースを初期化します。
	/// </summary>
	public AnnotationImportServiceTests() {
		this._tagsManager = new TagsManager(this._dbFactory, new TagModelFactory(), this._writeCoordinator);
		this._sut = new AnnotationImportService(this._dbFactory, this._writeCoordinator, this._tagsManager, this._reader, NullLogger<AnnotationImportService>.Instance);
	}

	/// <inheritdoc />
	public Task InitializeAsync() {
		return this._tagsManager.InitializeAsync();
	}

	/// <inheritdoc />
	public Task DisposeAsync() {
		this._tagsManager.Dispose();
		this._writeCoordinator.Dispose();
		this._dbFactory.Dispose();
		return Task.CompletedTask;
	}

	/// <summary>
	/// 未評価のファイルにだけ評価が付き、付けてある評価は変わらないことを検証します。
	/// </summary>
	[Fact]
	public async Task Import_RatesOnlyUnratedFiles() {
		await TestMediaItems.SeedAsync(this._dbFactory,
			TestMediaItems.Create(1, configure: x => x.Rate = -1),
			TestMediaItems.Create(2, configure: x => x.Rate = 0),
			TestMediaItems.Create(3, configure: x => x.Rate = 2),
			TestMediaItems.Create(4, configure: x => x.Rate = -1));
		this._reader.Set(1, 5);
		this._reader.Set(2, 3);
		this._reader.Set(3, 5);
		this._reader.Set(4, 0);

		var scan = await this._sut.ScanAsync(null);
		this._sut.CreatePreview(scan).Select(x => (x.File.MediaItemId, x.Rate)).ShouldBe([(1, 5), (2, 3)], ignoreOrder: true);
		var result = await this.ImportAsync(scan);

		result.ShouldBe(new AnnotationImportResult(2, 0));
		(await this.GetRatesAsync()).ShouldBe([5, 3, 2, -1]);
	}

	/// <summary>
	/// 調べたあとに付けた評価を、取り込みで上書きしないことを検証します。
	/// </summary>
	[Fact]
	public async Task Import_KeepsRateSetAfterScan() {
		await TestMediaItems.SeedAsync(this._dbFactory, TestMediaItems.Create(1, configure: x => x.Rate = -1));
		this._reader.Set(1, 5);
		var scan = await this._sut.ScanAsync(null);
		await using (var db = await this._dbFactory.CreateDbContextAsync()) {
			await db.MediaItems.ExecuteUpdateAsync(x => x.SetProperty(m => m.Rate, 1));
		}

		(await this.ImportAsync(scan, (_, _, _) => false)).RatedFileCount.ShouldBe(0);

		(await this.GetRatesAsync()).ShouldBe([1]);
	}

	/// <summary>
	/// 名前と別名で今あるタグに対応させ、ないタグだけを作り、付いているタグは外さないことを検証します。読み仮名が同じだけのタグは使いません。
	/// </summary>
	[Fact]
	public async Task Import_MatchesNameAndAlias() {
		await TestMediaItems.SeedAsync(this._dbFactory, TestMediaItems.Create(1), TestMediaItems.Create(2));
		var cat = await this.CreateTagAsync("猫", "ねこ", "Cat");
		var dog = await this.CreateTagAsync("Dog");
		var kept = await this.CreateTagAsync("残すタグ");
		await this.AddRelationAsync(1, kept.TagId);
		await this.AddRelationAsync(1, dog.TagId);
		this._reader.Set(1, null, "cat", "DOG", "ねこ");
		this._reader.Set(2, null, "猫", "cat");

		var scan = await this._sut.ScanAsync(null);
		// 付いているタグだけに当てはまるキーワードは、付けるものがないため出さない
		this.GetKeywords(scan).ShouldBe(["1: cat → 猫", "1: ねこ → ねこ (new)", "2: 猫 → 猫", "2: cat → 猫"], ignoreOrder: true);
		var result = await this.ImportAsync(scan);

		result.ShouldBe(new AnnotationImportResult(0, 2));
		(await this.GetTagNamesAsync(1)).ShouldBe(["Dog", "ねこ", "残すタグ", "猫"], ignoreOrder: true);
		(await this.GetTagNamesAsync(2)).ShouldBe(["猫"]);
		cat.UsageCount.Value.ShouldBe(2);
		this._tagsManager.Tags.Count.ShouldBe(4);
	}

	/// <summary>
	/// 階層のあるキーワードを親子のタグにし、末端のタグだけをファイルに付けることを検証します。今あるタグの親は変えません。
	/// </summary>
	[Fact]
	public async Task Import_CreatesHierarchy() {
		await TestMediaItems.SeedAsync(this._dbFactory, TestMediaItems.Create(1), TestMediaItems.Create(2));
		var japan = await this.CreateTagAsync("日本");
		// 階層のない書き方のファイルが先にあっても、親子になる
		this._reader.Set(1, null, "東京");
		this._reader.Set(2, null, "場所>日本>東京", "場所>海外>パリ");

		var scan = await this._sut.ScanAsync(null);
		// 上の階層としてだけ出てきたキーワードは、選ぶものには含めず、子と一緒に作る
		var tags = this._sut.CreatePreview(scan).SelectMany(x => x.Keywords).SelectMany(x => x.Tags).ToArray();
		tags.Distinct().Select(x => (x.Name, x.Parent?.Name, x.Parent?.Parent?.Name)).ShouldBe([("東京", "日本", null), ("パリ", "海外", "場所")], ignoreOrder: true);
		AnnotationTag.CountNewTags(tags).ShouldBe(4);
		await this.ImportAsync(scan);

		(await this.GetTagNamesAsync(1)).ShouldBe(["東京"]);
		(await this.GetTagNamesAsync(2)).ShouldBe(["パリ", "東京"], ignoreOrder: true);
		this.FindTag("東京").ParentTagId.ShouldBe(japan.TagId);
		this.FindTag("パリ").ParentTagId.ShouldBe(this.FindTag("海外").TagId);
		this.FindTag("海外").ParentTagId.ShouldBe(this.FindTag("場所").TagId);
		japan.ParentTagId.ShouldBeNull();
		await using var db = await this._dbFactory.CreateDbContextAsync();
		(await db.Tags.ToDictionaryAsync(x => x.TagId, x => x.ParentTagId))
			.ShouldBe(this._tagsManager.Tags.ToDictionary(x => x.TagId, x => x.ParentTagId), ignoreOrder: true);
	}

	/// <summary>
	/// 親子がファイルによって逆に書かれていても、循環しないことを検証します。
	/// </summary>
	[Fact]
	public async Task Import_ReversedHierarchy_DoesNotCreateCycle() {
		await TestMediaItems.SeedAsync(this._dbFactory, TestMediaItems.Create(1), TestMediaItems.Create(2));
		this._reader.Set(1, null, "A>B");
		this._reader.Set(2, null, "B>A", "A>A");

		await this.ImportAsync(await this._sut.ScanAsync(null));

		this.FindTag("B").ParentTagId.ShouldBe(this.FindTag("A").TagId);
		this.FindTag("A").ParentTagId.ShouldBeNull();
	}

	/// <summary>
	/// 新しいタグを作らない場合は、今あるタグだけを付けることを検証します。
	/// </summary>
	[Fact]
	public async Task Import_WithoutNewTags_UsesExistingTagsOnly() {
		await TestMediaItems.SeedAsync(this._dbFactory, TestMediaItems.Create(1), TestMediaItems.Create(2));
		await this.CreateTagAsync("猫");
		this._reader.Set(1, 4, "猫", "犬");
		this._reader.Set(2, null, "動物>犬");

		var scan = await this._sut.ScanAsync(null);
		var result = await this.ImportAsync(scan, (_, _, tag) => tag?.ExistingTag is not null);

		result.ShouldBe(new AnnotationImportResult(0, 1));
		(await this.GetTagNamesAsync(1)).ShouldBe(["猫"]);
		this._tagsManager.Tags.ShouldHaveSingleItem();
		(await this.GetRatesAsync()).ShouldBe([0, 0]);
	}

	/// <summary>
	/// 複数のタグに当てはまるキーワードは、名前が同じタグを先頭にしてすべての候補を出し、ファイルごとに選んだタグだけを付けることを検証します。
	/// 取り込んだあとは、選ばなかったタグを付けるものとして出しません。
	/// </summary>
	/// <param name="selectedNames">選ぶタグの名前</param>
	[Theory]
	[InlineData("東京都")]
	[InlineData("東京", "東京旅行")]
	public async Task Import_MultipleCandidates_AddsSelectedTags(params string[] selectedNames) {
		await TestMediaItems.SeedAsync(this._dbFactory, TestMediaItems.Create(1), TestMediaItems.Create(2));
		await this.CreateTagAsync("東京都", alias: "東京");
		await this.CreateTagAsync("東京旅行", alias: "東京");
		await this.CreateTagAsync("東京");
		this._reader.Set(1, null, "東京");
		this._reader.Set(2, null, "東京", "新しい");

		var scan = await this._sut.ScanAsync(null);
		this.GetKeywords(scan).ShouldBe(["1: 東京 → 東京, 東京都, 東京旅行", "2: 東京 → 東京, 東京都, 東京旅行", "2: 新しい → 新しい (new)"], ignoreOrder: true);
		var result = await this.ImportAsync(scan, (id, _, tag) => tag is not null && (id == 1 ? selectedNames.Contains(tag.Name) : tag.Name == "東京旅行"));

		result.TaggedFileCount.ShouldBe(2);
		(await this.GetTagNamesAsync(1)).ShouldBe(selectedNames, ignoreOrder: true);
		(await this.GetTagNamesAsync(2)).ShouldBe(["東京旅行"]);
		this.GetKeywords(await this._sut.ScanAsync(null)).ShouldBe(["2: 新しい → 新しい (new)"]);
	}

	/// <summary>
	/// 調べてから取り込むまでにタグが変わった場合に、統合されたタグは統合先を、同じ名前で作られたタグはそのタグを使い、削除されたタグは付けないことを検証します。
	/// </summary>
	[Fact]
	public async Task Import_TagsChangedAfterScan_UsesCurrentTags() {
		await TestMediaItems.SeedAsync(this._dbFactory, TestMediaItems.Create(1), TestMediaItems.Create(2), TestMediaItems.Create(3));
		var merged = await this.CreateTagAsync("ネコ");
		var target = await this.CreateTagAsync("猫");
		var deleted = await this.CreateTagAsync("消すタグ");
		this._reader.Set(1, null, "ネコ");
		this._reader.Set(2, null, "場所>あとで作るタグ");
		this._reader.Set(3, null, "消すタグ");
		var scan = await this._sut.ScanAsync(null);
		var selections = CreateSelections(this._sut.CreatePreview(scan));
		await this._tagsManager.MergeTagAsync(merged, target);
		await this._tagsManager.DeleteTagAsync(deleted);
		await this.CreateTagAsync("あとで作るタグ");

		var result = await this._sut.ImportAsync(selections);

		result.TaggedFileCount.ShouldBe(2);
		(await this.GetTagNamesAsync(1)).ShouldBe(["猫"]);
		(await this.GetTagNamesAsync(2)).ShouldBe(["あとで作るタグ"]);
		(await this.GetTagNamesAsync(3)).ShouldBeEmpty();
		this._tagsManager.Tags.Select(x => x.TagName).ShouldBe(["猫", "あとで作るタグ"], ignoreOrder: true);
	}

	/// <summary>
	/// 2 回取り込んでも、2 回目は何も変わらないことを検証します。
	/// </summary>
	[Fact]
	public async Task Import_Twice_DoesNothing() {
		await TestMediaItems.SeedAsync(this._dbFactory, TestMediaItems.Create(1));
		this._reader.Set(1, 4, "場所>東京");
		var scan = await this._sut.ScanAsync(null);
		await this.ImportAsync(scan);

		// 調べ直さずに同じ結果を取り込んでも、重ねて付けない
		(await this.ImportAsync(scan)).ShouldBe(new AnnotationImportResult(0, 0));

		this._sut.CreatePreview(await this._sut.ScanAsync(null)).ShouldBeEmpty();
		this.FindTag("東京").UsageCount.Value.ShouldBe(1);
	}

	/// <summary>
	/// 指定したファイルだけを調べ、フォルダグループは調べず、読めないファイルは数えて残りを続けることを検証します。
	/// </summary>
	[Fact]
	public async Task Scan_CountsFailuresAndSkipsFolderGroups() {
		await TestMediaItems.SeedAsync(this._dbFactory,
			TestMediaItems.Create(1),
			TestMediaItems.Create(2),
			TestMediaItems.Create(3, "/media/group", MediaType.FolderGroup),
			TestMediaItems.Create(4));
		this._reader.SetFailure(1);
		this._reader.Set(2, 5);
		this._reader.Set(3, 5);
		this._reader.Set(4, 5);

		var scan = await this._sut.ScanAsync([1, 2, 3]);

		(scan.ScannedCount, scan.FailedCount).ShouldBe((2, 1));
		scan.Files.ShouldHaveSingleItem().File.ShouldBe(new AnnotationTargetFile(2, TestMediaItems.Create(2).FilePath, null, TestMediaItems.Create(2).ThumbnailSize));
	}

	/// <summary>
	/// 中止すると、調べるのをやめることを検証します。
	/// </summary>
	[Fact]
	public async Task Scan_Canceled_Throws() {
		await TestMediaItems.SeedAsync(this._dbFactory, TestMediaItems.Create(1), TestMediaItems.Create(2));
		using var cts = new CancellationTokenSource();
		this._reader.OnRead = cts.Cancel;

		await Should.ThrowAsync<OperationCanceledException>(() => this._sut.ScanAsync(null, cancellationToken: cts.Token));

		this._reader.ReadCount.ShouldBe(1);
	}

	/// <summary>
	/// 保存した評価とタグを、表示中のファイルに反映するために通知することを検証します。
	/// </summary>
	[Fact]
	public async Task Import_NotifiesSavedValues() {
		await TestMediaItems.SeedAsync(this._dbFactory, TestMediaItems.Create(1), TestMediaItems.Create(2));
		this._reader.Set(1, 4);
		this._reader.Set(2, null, "猫");
		var received = new List<ImportedAnnotations>();
		using var subscription = FileNotifications.AnnotationsImported.Subscribe(received.Add);

		await this.ImportAsync(await this._sut.ScanAsync(null));

		received.SelectMany(x => x.Rates).ShouldBe([new(1, 4)]);
		var tags = received.SelectMany(x => x.Tags).ShouldHaveSingleItem();
		tags.Key.ShouldBe(2);
		tags.Value.ShouldBe([this.FindTag("猫")]);
	}

	/// <summary>
	/// タグの保存に失敗した場合に、作りかけのタグが残らないことを検証します。
	/// </summary>
	[Fact]
	public async Task ImportTags_Failure_KeepsEverything() {
		await TestMediaItems.SeedAsync(this._dbFactory, TestMediaItems.Create(1));
		// データベースにだけある名前を使い、作る途中で一意制約の違反にする
		await using (var db = await this._dbFactory.CreateDbContextAsync()) {
			db.Tags.Add(new Tag { TagName = "重複", Detail = string.Empty, TagAliases = [], MediaItemTags = [] });
			await db.SaveChangesAsync();
		}
		this._reader.Set(1, null, "新しい", "重複");

		var scan = await this._sut.ScanAsync(null);
		await Should.ThrowAsync<DbUpdateException>(() => this.ImportAsync(scan));

		this._tagsManager.Tags.ShouldBeEmpty();
		await using var verifyDb = await this._dbFactory.CreateDbContextAsync();
		(await verifyDb.Tags.CountAsync()).ShouldBe(1);
		(await verifyDb.MediaItemTags.CountAsync()).ShouldBe(0);
	}

	/// <summary>
	/// 件数が SQLite の変数の上限を超えても取り込めることを検証します。
	/// </summary>
	[Fact]
	public async Task Import_OverSqliteVariableLimit() {
		var ids = await TestMediaItems.SeedOverSqliteVariableLimitAsync(this._dbFactory);
		foreach (var id in ids) {
			this._reader.Set(id, 3, "猫");
		}

		var result = await this.ImportAsync(await this._sut.ScanAsync(ids));

		result.ShouldBe(new AnnotationImportResult(ids.Length, ids.Length));
	}

	/// <summary>
	/// ライブラリ全体を調べるときは、クラウドにしかないファイルを、ダウンロードしてよい設定の場合だけ読み、
	/// ファイルを選んだときは、設定によらず読むことを検証します。
	/// </summary>
	/// <param name="scanMode">クラウドにしかないファイルの扱い</param>
	/// <param name="isSelected">ファイルを選んで調べるかどうか</param>
	/// <param name="expectedIds">読むファイルの ID</param>
	[Theory]
	[InlineData(CloudOnlyFileScanMode.RegisterWithoutDownload, false, new[] { 1L })]
	[InlineData(CloudOnlyFileScanMode.RegisterWithoutDownload, true, new[] { 1L, 2L })]
	[InlineData(CloudOnlyFileScanMode.Download, false, new[] { 1L, 2L })]
	public async Task Scan_ReadsCloudOnlyFilesOnlyWhenAllowed(CloudOnlyFileScanMode scanMode, bool isSelected, long[] expectedIds) {
		await TestMediaItems.SeedAsync(this._dbFactory,
			TestMediaItems.Create(1, configure: x => x.Rate = -1),
			TestMediaItems.Create(2, configure: x => x.Rate = -1));
		this._reader.Set(1, 5);
		this._reader.Set(2, 5);
		var policy = new TestCloudOnlyFiles(TestMediaItems.Create(2).FilePath).CreatePolicy(TestConfigModelFactory.Create(), scanMode);
		var sut = new AnnotationImportService(this._dbFactory, this._writeCoordinator, this._tagsManager, this._reader, NullLogger<AnnotationImportService>.Instance, policy);

		var scan = await sut.ScanAsync(isSelected ? [1, 2] : null);

		sut.CreatePreview(scan).Select(x => x.File.MediaItemId).ShouldBe(expectedIds, ignoreOrder: true);
		this._reader.ReadCount.ShouldBe(expectedIds.Length);
	}

	/// <summary>
	/// 調べた結果のうち、選んだ評価とタグを取り込みます。
	/// </summary>
	/// <param name="scan">調べた結果</param>
	/// <param name="isSelected">ファイルの ID・キーワード・タグの組み合わせを選ぶかどうか。評価の場合は、キーワードとタグが <c>null</c>。省略すると、評価と先頭のタグを選ぶ</param>
	/// <returns>取り込んだ結果</returns>
	private Task<AnnotationImportResult> ImportAsync(AnnotationScanResult scan, Func<long, KeywordMatch?, AnnotationTag?, bool>? isSelected = null) {
		return this._sut.ImportAsync(CreateSelections(this._sut.CreatePreview(scan), isSelected));
	}

	/// <summary>
	/// 取り込むことにした内容を作ります。
	/// </summary>
	/// <param name="files">取り込めるものがあるファイル</param>
	/// <param name="isSelected"><see cref="ImportAsync"/> と同じ</param>
	/// <returns>取り込むことにした内容</returns>
	private static AnnotationImportSelection[] CreateSelections(IReadOnlyList<AnnotationImportFile> files, Func<long, KeywordMatch?, AnnotationTag?, bool>? isSelected = null) {
		isSelected ??= (_, keyword, tag) => tag == keyword?.Tags[0];
		return [.. files.Select(x => new AnnotationImportSelection(
			x.File.MediaItemId,
			isSelected(x.File.MediaItemId, null, null) ? x.Rate : null,
			[.. x.Keywords.SelectMany(k => k.Tags.Where(tag => isSelected(x.File.MediaItemId, k, tag)))]))];
	}

	/// <summary>
	/// 付けるタグを選ぶキーワードを、比べやすい文字列で取得します。
	/// </summary>
	/// <param name="scan">調べた結果</param>
	/// <returns>「ファイルの ID: キーワード → 付けられるタグ」。新しく作るタグには (new) を付ける</returns>
	private string[] GetKeywords(AnnotationScanResult scan) {
		return [.. this._sut.CreatePreview(scan).SelectMany(x => x.Keywords.Select(k =>
			$"{x.File.MediaItemId}: {k.Name} → {string.Join(", ", k.Tags.Select(tag => tag.ExistingTag is null ? $"{tag.Name} (new)" : tag.Name))}"))];
	}

	/// <summary>
	/// タグを作ります。
	/// </summary>
	/// <param name="name">タグ名</param>
	/// <param name="ruby">読み仮名</param>
	/// <param name="alias">別名</param>
	/// <returns>作ったタグ</returns>
	private async Task<ITagModel> CreateTagAsync(string name, string? ruby = null, string? alias = null) {
		ITagAliasModel[] aliases = alias is null ? [] : [new TagAliasModel(new TagAlias { Alias = alias })];
		return (await this._tagsManager.CreateTagImmediatelyAsync(null, name, ruby, string.Empty, aliases)).ShouldNotBeNull();
	}

	/// <summary>
	/// 名前でタグを取得します。
	/// </summary>
	/// <param name="name">タグ名</param>
	/// <returns>タグ</returns>
	private ITagModel FindTag(string name) {
		return this._tagsManager.Tags.Single(x => x.TagName == name);
	}

	/// <summary>
	/// ファイルにタグを付けます。
	/// </summary>
	/// <param name="mediaItemId">ファイルの ID</param>
	/// <param name="tagId">タグの ID</param>
	private async Task AddRelationAsync(long mediaItemId, int tagId) {
		await using var db = await this._dbFactory.CreateDbContextAsync();
		db.MediaItemTags.Add(new MediaItemTag { MediaItemId = mediaItemId, TagId = tagId });
		await db.SaveChangesAsync();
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
	/// ファイルに付いているタグの名前を取得します。
	/// </summary>
	/// <param name="mediaItemId">ファイルの ID</param>
	/// <returns>タグの名前</returns>
	private async Task<string[]> GetTagNamesAsync(long mediaItemId) {
		await using var db = await this._dbFactory.CreateDbContextAsync();
		return await db.MediaItemTags.Where(x => x.MediaItemId == mediaItemId).Select(x => x.Tag.TagName).ToArrayAsync();
	}
}