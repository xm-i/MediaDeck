using MediaDeck.Composition.Database;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces.Files;
using MediaDeck.Composition.Interfaces.Tags;
using MediaDeck.Core.Models.Files.SearchConditions;
using MediaDeck.Core.Models.Statistics;
using MediaDeck.ViewModels.Tools;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using R3;
using Shouldly;

namespace MediaDeck.Core.Tests.ViewModels.Tools;

/// <summary>
/// <see cref="StatisticsViewModel"/> の集計の読み込みと、行の組み立てを検証します。
/// </summary>
public sealed class StatisticsViewModelTests {
	private static readonly TimeSpan Timeout = TestTimeouts.Wait;
	private static readonly LibraryStatistics Statistics = new(
		TotalCount: 10,
		TotalFileSize: 3072,
		MediaTypes: [new MediaTypeStatistics(MediaType.Image, 8, 2048), new MediaTypeStatistics(MediaType.Video, 2, 1024)],
		TakenYears: [new YearStatistics(2024, 6), new YearStatistics(2023, 3)],
		NoTakenTimeCount: 1,
		TopTags: [new TagUsageStatistics(7, "cat", 4)],
		UntaggedCount: 5,
		UnratedCount: 0,
		MissingCount: 2);

	/// <summary>
	/// 集計が終わると結果を表示し、集計中の表示を消すことを検証します。
	/// </summary>
	[Fact]
	public async Task LoadAsync_ShowsStatistics() {
		using var dbFactory = new SqliteTestDbFactory();
		await TestMediaItems.SeedAsync(dbFactory, TestMediaItems.Create(1), TestMediaItems.Create(2, mediaType: MediaType.Video));
		using var viewModel = CreateViewModel(dbFactory);

		await viewModel.LoadAsync();

		viewModel.MediaTypeRows.Value.Select(x => x.Label).ShouldBe(["Group_MediaType_Image", "Group_MediaType_Video"], ignoreOrder: true);
		viewModel.SummaryText.Value.ShouldNotBeEmpty();
		viewModel.HasError.Value.ShouldBeFalse();
		viewModel.IsLoading.Value.ShouldBeFalse();
	}

	/// <summary>
	/// 集計に失敗するとエラーを表示して集計中の表示を消し、集計し直して成功するとエラーが消えることを検証します。
	/// </summary>
	[Fact]
	public async Task LoadAsync_WhenAggregationFails_ShowsErrorUntilReloaded() {
		using var dbFactory = new SqliteTestDbFactory();
		var failingFactory = new Mock<IDbContextFactory<MediaDeckDbContext>>();
		failingFactory.SetupSequence(x => x.CreateDbContextAsync(It.IsAny<CancellationToken>()))
			.ThrowsAsync(new InvalidOperationException("集計の失敗"))
			.ReturnsAsync(dbFactory.CreateDbContext());
		using var viewModel = CreateViewModel(failingFactory.Object);

		await viewModel.LoadAsync();

		viewModel.HasError.Value.ShouldBeTrue();
		viewModel.IsLoading.Value.ShouldBeFalse();

		await viewModel.LoadAsync();

		viewModel.HasError.Value.ShouldBeFalse();
		viewModel.IsLoading.Value.ShouldBeFalse();
	}

	/// <summary>
	/// データベースの問い合わせが同期的に実行されても、呼び出し元（UI スレッド）を止めずに集計することを検証します。
	/// </summary>
	[Fact]
	public async Task LoadAsync_DoesNotBlockCallerWhileAggregating() {
		using var dbFactory = new SqliteTestDbFactory();
		using var resume = new ManualResetEventSlim();
		var blockingFactory = new Mock<IDbContextFactory<MediaDeckDbContext>>();
		blockingFactory.Setup(x => x.CreateDbContextAsync(It.IsAny<CancellationToken>())).Returns(() => {
			resume.Wait(Timeout);
			return Task.FromResult(dbFactory.CreateDbContext());
		});
		using var viewModel = CreateViewModel(blockingFactory.Object);

		var loading = viewModel.LoadAsync();
		viewModel.IsLoading.Value.ShouldBeTrue();
		resume.Set();

		await loading.WaitAsync(Timeout);
		viewModel.IsLoading.Value.ShouldBeFalse();
	}

	/// <summary>
	/// 集計中にもう一度読み込んでも集計を重ねず、集計中の表示を最初の集計が終わるまで続けることを検証します。
	/// </summary>
	[Fact]
	public async Task LoadAsync_WhileLoading_DoesNotStartAnotherAggregation() {
		using var dbFactory = new SqliteTestDbFactory();
		var pending = new TaskCompletionSource<MediaDeckDbContext>(TaskCreationOptions.RunContinuationsAsynchronously);
		var pendingFactory = new Mock<IDbContextFactory<MediaDeckDbContext>>();
		pendingFactory.Setup(x => x.CreateDbContextAsync(It.IsAny<CancellationToken>())).Returns(pending.Task);
		using var viewModel = CreateViewModel(pendingFactory.Object);

		var loading = viewModel.LoadAsync();
		await viewModel.LoadAsync().WaitAsync(Timeout);

		viewModel.IsLoading.Value.ShouldBeTrue();
		pending.SetResult(dbFactory.CreateDbContext());
		await loading.WaitAsync(Timeout);
		pendingFactory.Verify(x => x.CreateDbContextAsync(It.IsAny<CancellationToken>()), Times.Once);
		viewModel.IsLoading.Value.ShouldBeFalse();
	}

	/// <summary>
	/// 集計中にウィンドウが閉じられて破棄され、そのあとで集計が進んでも、例外にならず、結果を表示しないことを検証します。
	/// </summary>
	[Fact]
	public async Task LoadAsync_WhenDisposedWhileLoading_DoesNotThrow() {
		using var dbFactory = new SqliteTestDbFactory();
		var pendingFactory = new PendingDbContextFactory();
		var viewModel = CreateViewModel(pendingFactory);

		var loading = viewModel.LoadAsync();
		await pendingFactory.Started.WaitAsync(Timeout);
		viewModel.Dispose();
		pendingFactory.Pending.SetResult(dbFactory.CreateDbContext());

		await loading.WaitAsync(Timeout);
		viewModel.SummaryText.Value.ShouldBeEmpty();
		viewModel.HasError.Value.ShouldBeFalse();
	}

	/// <summary>
	/// 集計中に破棄され、そのあとで集計が失敗しても、例外にならず、エラーを表示しないことを検証します。
	/// </summary>
	[Fact]
	public async Task LoadAsync_WhenAggregationFailsAfterDisposed_DoesNotThrow() {
		var pendingFactory = new PendingDbContextFactory();
		var viewModel = CreateViewModel(pendingFactory);

		var loading = viewModel.LoadAsync();
		await pendingFactory.Started.WaitAsync(Timeout);
		viewModel.Dispose();
		pendingFactory.Pending.SetException(new InvalidOperationException("集計の失敗"));

		await loading.WaitAsync(Timeout);
		viewModel.HasError.Value.ShouldBeFalse();
	}

	/// <summary>
	/// 集計中に破棄されると集計を中断し、中断を失敗としてログに残さないことを検証します。
	/// </summary>
	[Fact]
	public async Task LoadAsync_WhenDisposedWhileLoading_CancelsAggregation() {
		var pendingFactory = new PendingDbContextFactory { IsCancelable = true };
		var logger = new Mock<ILogger<StatisticsViewModel>>();
		var viewModel = CreateViewModel(pendingFactory, logger.Object);

		var loading = viewModel.LoadAsync();
		await pendingFactory.Started.WaitAsync(Timeout);
		viewModel.Dispose();

		// 集計を終わらせなくても、中断によって読み込みが終わる
		await loading.WaitAsync(Timeout);
		logger.Invocations.ShouldBeEmpty();
	}

	/// <summary>
	/// 種類別の行は種類名・件数・容量を持ち、その種類で検索することを検証します。
	/// </summary>
	[Fact]
	public void BuildMediaTypeRows_SearchByMediaType() {
		var rows = StatisticsViewModel.BuildMediaTypeRows(Statistics, new StubStringProvider());

		rows.Select(x => x.Label).ShouldBe(["Group_MediaType_Image", "Group_MediaType_Video"]);
		rows[0].Ratio.ShouldBe(1);
		rows[1].Ratio.ShouldBe(0.25);
		rows[0].DetailText.ShouldNotBeEmpty();
		var condition = rows[1].SearchConditions.Single().ShouldBeOfType<PropertySearchCondition>();
		condition.PropertyName.ShouldBe("MediaType");
		condition.Value.ShouldBe("Video");
		condition.IsConfigured.ShouldBeTrue();
	}

	/// <summary>
	/// 撮影年の行はその年の範囲で検索し、撮影日時なしの行は検索しないことを検証します。
	/// </summary>
	[Fact]
	public void BuildYearRows_SearchByYearRange() {
		var rows = StatisticsViewModel.BuildYearRows(Statistics, new StubStringProvider());

		rows.Select(x => x.Label).ShouldBe(["2024", "2023", "Statistics_NoTakenTime"]);
		var conditions = rows[0].SearchConditions.Cast<PropertySearchCondition>().ToArray();
		conditions.Select(x => (x.PropertyName, x.Operator, x.Value)).ShouldBe([
			("TakenTime", SearchTypeComparison.GreaterThanOrEqual, "2024-01-01"),
			("TakenTime", SearchTypeComparison.LessThan, "2025-01-01"),
		]);
		conditions.ShouldAllBe(x => x.WherePredicate != null);
		rows[2].CanSearch.ShouldBeFalse();
	}

	/// <summary>
	/// タグの行はそのタグで検索することを検証します。
	/// </summary>
	[Fact]
	public void BuildTagRows_SearchByTag() {
		var tagCondition = new Mock<ISearchCondition>().Object;
		var requested = new List<int>();

		var rows = StatisticsViewModel.BuildTagRows(Statistics, id => {
			requested.Add(id);
			return tagCondition;
		});

		rows.Single().Label.ShouldBe("cat");
		rows.Single().SearchConditions.ShouldBe([tagCondition]);
		requested.ShouldBe([7]);
	}

	/// <summary>
	/// 行を選ぶと、その行の条件と、今の条件に足すときの追加先を知らせることを検証します。
	/// </summary>
	[Fact]
	public void RequestSearch_NotifiesConditionsAndTarget() {
		using var dbFactory = new SqliteTestDbFactory();
		using var viewModel = CreateViewModel(dbFactory);
		var row = StatisticsViewModel.BuildCleanupRows(Statistics, new StubStringProvider())[0];
		var requests = new List<StatisticsSearchRequest>();
		using var subscription = viewModel.SearchRequested.Subscribe(requests.Add);

		viewModel.RequestSearch(row);
		viewModel.RequestSearch(row, SearchConditionRowTarget.ForRow(1));

		requests.ShouldBe([
			new StatisticsSearchRequest(row.SearchConditions, null),
			new StatisticsSearchRequest(row.SearchConditions, SearchConditionRowTarget.ForRow(1)),
		]);
	}

	/// <summary>
	/// 整理状況の行がタグなし・評価なし・ファイルなしの条件で検索することを検証します。
	/// </summary>
	[Fact]
	public void BuildCleanupRows_SearchByCleanupConditions() {
		var rows = StatisticsViewModel.BuildCleanupRows(Statistics, new StubStringProvider());

		rows.Select(x => x.Label).ShouldBe(["Statistics_Untagged", "Statistics_Unrated", "Statistics_Missing"]);
		rows.Select(x => x.Ratio).ShouldBe([0.5, 0d, 0.2]);
		rows.SelectMany(x => x.SearchConditions).Cast<PropertySearchCondition>()
			.Select(x => (x.PropertyName, x.Operator, x.Value))
			.ShouldBe([
				("TagCount", SearchTypeComparison.Equal, "0"),
				("Rate", SearchTypeComparison.LessThan, "1"),
				("IsExists", SearchTypeComparison.Equal, "False"),
			]);
		rows.SelectMany(x => x.SearchConditions).ShouldAllBe(x => x.WherePredicate != null);
	}

	/// <summary>
	/// 評価なしの行の条件が、評価が -1（未評価の既定値）と 0 のアイテムに一致し、評価済みのアイテムには一致しないことを検証します（#376）。
	/// </summary>
	/// <param name="rate">評価</param>
	/// <param name="expected">一致するかどうか</param>
	[Theory]
	[InlineData(-1, true)]
	[InlineData(0, true)]
	[InlineData(1, false)]
	[InlineData(5, false)]
	public void BuildCleanupRows_UnratedConditionMatchesUnratedItemsOnly(int rate, bool expected) {
		var row = StatisticsViewModel.BuildCleanupRows(Statistics, new StubStringProvider()).Single(x => x.Label == "Statistics_Unrated");

		var predicate = row.SearchConditions.Single().WherePredicate.ShouldNotBeNull().Compile();

		predicate(TestMediaItems.Create(1, configure: x => x.Rate = rate)).ShouldBe(expected);
	}

	/// <summary>
	/// テスト対象の ViewModel を作ります。
	/// </summary>
	/// <param name="dbFactory">集計に使うデータベースファクトリ</param>
	/// <param name="logger">ロガー（省略時は何も記録しない）</param>
	/// <returns>テスト対象の ViewModel</returns>
	private static StatisticsViewModel CreateViewModel(IDbContextFactory<MediaDeckDbContext> dbFactory, ILogger<StatisticsViewModel>? logger = null) {
		return new StatisticsViewModel(
			new LibraryStatisticsService(dbFactory),
			new Mock<ITagsManager>().Object,
			new StubStringProvider(),
			logger ?? NullLogger<StatisticsViewModel>.Instance);
	}

	/// <summary>
	/// <see cref="Pending"/> を完了させるまで集計を待たせるデータベースファクトリです。
	/// </summary>
	private sealed class PendingDbContextFactory : IDbContextFactory<MediaDeckDbContext> {
		private readonly TaskCompletionSource _started = new(TaskCreationOptions.RunContinuationsAsynchronously);

		/// <summary>
		/// 集計が始まると完了するタスクを取得します。
		/// </summary>
		public Task Started {
			get {
				return this._started.Task;
			}
		}

		/// <summary>
		/// 待たせている集計を進めるためのタスクを取得します。
		/// </summary>
		public TaskCompletionSource<MediaDeckDbContext> Pending {
			get;
		} = new(TaskCreationOptions.RunContinuationsAsynchronously);

		/// <summary>
		/// 待たせている間に、キャンセルで中断できるかどうかを取得します。
		/// </summary>
		public bool IsCancelable {
			get;
			init;
		}

		/// <inheritdoc />
		public MediaDeckDbContext CreateDbContext() {
			throw new NotSupportedException();
		}

		/// <inheritdoc />
		public Task<MediaDeckDbContext> CreateDbContextAsync(CancellationToken cancellationToken = default) {
			this._started.TrySetResult();
			return this.IsCancelable ? this.Pending.Task.WaitAsync(cancellationToken) : this.Pending.Task;
		}
	}
}