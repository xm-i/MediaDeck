using System.Collections.Specialized;
using MediaDeck.Composition.Database;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces;
using MediaDeck.Composition.Interfaces.Files;
using MediaDeck.Composition.Interfaces.MediaItemTypes.ViewModels;
using MediaDeck.Composition.Interfaces.Primitives;
using MediaDeck.Composition.Interfaces.Services;
using MediaDeck.Composition.Interfaces.Threading;
using MediaDeck.Composition.Objects;
using MediaDeck.Composition.Stores.Config.Model;
using MediaDeck.Composition.Stores.State.Model;
using MediaDeck.Composition.Tables;
using MediaDeck.Core.Models.Files.SearchConditions;
using MediaDeck.Core.Models.NotificationDispatcher;
using MediaDeck.MediaItemTypes.Pdf.Models;
using MediaDeck.ViewModels.Panes.RepositoryPanes;
using MediaDeck.ViewModels.Panes.ViewerPanes;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Moq;
using R3;
using Shouldly;

namespace MediaDeck.Core.Tests.ViewModels.Panes.RepositoryPanes;

/// <summary>
/// <see cref="ViewHistoryRepositoryViewModel"/> と <see cref="LibraryFileSelector"/> の結合テスト。
/// </summary>
[Collection(FileNotificationsCollection.Name)]
public sealed class ViewHistoryRepositoryViewModelTests {
	private static readonly DateTime BaseTime = new(2026, 12, 1, 10, 0, 0);

	/// <summary>
	/// 表示すると新しい順に並び、表示したままファイルを開くと、ほかの項目を作り直さずに先頭へ移ることを検証します。
	/// </summary>
	[Fact]
	public void Show_ListsRecentFilesAndFollowsNewViews() {
		using var env = new TestEnvironment();
		env.Seed(1, 2, 3);
		env.View((1, BaseTime), (2, BaseTime.AddHours(1)), (3, BaseTime.AddHours(2)));

		env.History.Show();
		env.WaitForItems(3, 2, 1);
		var item = env.History.Items[0];
		item.FileName.ShouldBe(Path.GetFileName(TestMediaItems.Create(3).FilePath));
		item.ViewedTimeText.ShouldBe("2026/12/01 12:00");
		item.ToString().ShouldBe($"{item.FileName} 2026/12/01 12:00");
		item.ThumbnailUri.ShouldNotBeNull().ShouldEndWith("/3.webp");
		env.History.IsEmpty.Value.ShouldBeFalse();

		var changes = new List<NotifyCollectionChangedAction>();
		env.History.Items.CollectionChanged += (_, e) => changes.Add(e.Action);
		env.View((1, BaseTime.AddHours(3)));
		FileNotifications.ViewHistoryRecorded.OnNext(Unit.Default);
		env.WaitForItems(1, 3, 2);
		// スクロール位置を保つため、一覧を作り直さない
		changes.ShouldBe([NotifyCollectionChangedAction.Remove, NotifyCollectionChangedAction.Add]);
		env.History.Items[1].ShouldBeSameAs(item);
	}

	/// <summary>
	/// 続きは末尾に 1 件ずつ加わり、続きを読み込んだあとに読み直しても読み込んだ数を保ち、最後まで重複も抜けもないことを検証します。
	/// </summary>
	[Fact]
	public void LoadMore_AppendsOlderFilesUntilEnd() {
		const int total = (ViewHistoryRepositoryViewModel.PageSize * 2) + 3;
		using var env = new TestEnvironment();
		env.Seed([.. Enumerable.Range(1, total).Select(x => (long)x)]);
		env.View([.. Enumerable.Range(1, total).Select(x => ((long)x, BaseTime.AddMinutes(x)))]);
		env.History.LoadMore();
		env.History.Show();
		env.WaitForItems(Descending(total, ViewHistoryRepositoryViewModel.PageSize));

		var changes = new HashSet<NotifyCollectionChangedAction>();
		env.History.Items.CollectionChanged += (_, e) => changes.Add(e.Action);
		// 続きを読み込んでいる間に末尾の項目が何度も表示されても、続きは一度だけ読み込む
		using (env.HoldReads()) {
			env.History.LoadMore();
			env.History.LoadMore();
		}
		env.WaitForItems(Descending(total, ViewHistoryRepositoryViewModel.PageSize * 2));
		// 一覧を作り直すとスクロール位置が失われる
		changes.ShouldBe([NotifyCollectionChangedAction.Add]);

		// まだ一覧にないファイルを開くと先頭に加わり、押し出された分は続きとして読み込める
		env.View((1, BaseTime.AddDays(1)));
		FileNotifications.ViewHistoryRecorded.OnNext(Unit.Default);
		env.WaitForItems([1, .. Descending(total, (ViewHistoryRepositoryViewModel.PageSize * 2) - 1)]);
		env.History.LoadMore();
		env.WaitForItems([1, .. Descending(total, total - 1)]);

		// 続きがなくなったあとに読み直しても、全件がそろったままになる
		env.History.LoadMore();
		env.View((2, BaseTime.AddDays(2)));
		FileNotifications.ViewHistoryRecorded.OnNext(Unit.Default);
		env.WaitForItems([2, 1, .. Descending(total, total - 2)]);

		static long[] Descending(int first, int count) {
			return [.. Enumerable.Range(0, count).Select(x => (long)(first - x))];
		}
	}

	/// <summary>
	/// 続きの読み込みと読み直しを同時に求めても、重複や抜けがないことを検証します。
	/// </summary>
	[Fact]
	public void LoadMore_WithRefresh_KeepsItemsConsistent() {
		const int total = ViewHistoryRepositoryViewModel.PageSize + 10;
		using var env = new TestEnvironment();
		env.Seed([.. Enumerable.Range(1, total).Select(x => (long)x)]);
		env.View([.. Enumerable.Range(1, total).Select(x => ((long)x, BaseTime.AddMinutes(x)))]);
		env.History.Show();
		env.WaitUntil(() => env.History.Items.Count == ViewHistoryRepositoryViewModel.PageSize);

		env.View((5, BaseTime.AddDays(1)), (total - 1, BaseTime.AddDays(2)));
		env.History.LoadMore();
		FileNotifications.ViewHistoryRecorded.OnNext(Unit.Default);
		env.WaitForItems([total - 1, 5, .. Enumerable.Range(1, total).Reverse().Where(x => x is not (5 or (total - 1))).Select(x => (long)x)]);
	}

	/// <summary>
	/// 重複を含めるように変えると、開いた回数だけ並べ直してタブの状態に残し、選んだ行はその行のまま保つことを検証します。
	/// </summary>
	[Fact]
	public void ShowDuplicates_ListsEveryViewAndKeepsSelectedRow() {
		using var env = new TestEnvironment();
		env.Seed(1, 2);
		env.View((1, BaseTime), (2, BaseTime.AddHours(1)), (1, BaseTime.AddHours(2)));
		env.History.Show();
		env.WaitForItems(1, 2);
		env.History.Select(env.History.Items[0]);
		env.WaitForSelection(1);

		env.History.ShowDuplicates.Value = true;
		env.TabState.ShowViewHistoryDuplicates.Value.ShouldBeTrue();
		env.WaitForItems(1, 2, 1);
		env.History.SelectedItem.Value.ShouldBe(env.History.Items[0]);

		// 同じファイルの別の行を選んでも、詳細ペインのファイルは読み込み直さない
		var selection = env.Library.SelectedFiles.Value;
		env.History.Select(env.History.Items[2]);
		env.History.SelectedItem.Value.ShouldBe(env.History.Items[2]);
		env.Library.SelectedFiles.Value.ShouldBeSameAs(selection);

		// 開き直すと行が増えるだけで、選んだ行は変わらない
		env.View((1, BaseTime.AddHours(3)));
		FileNotifications.ViewHistoryRecorded.OnNext(Unit.Default);
		env.WaitForItems(1, 1, 2, 1);
		env.History.SelectedItem.Value.ShouldBe(env.History.Items[3]);

		// 別のファイルから、2 行目以降を直接選んでも、その行が選ばれる
		env.History.Select(env.History.Items[2]);
		env.WaitForSelection(2);
		env.History.Select(env.History.Items[1]);
		env.WaitForSelection(1);
		env.History.SelectedItem.Value.ShouldBe(env.History.Items[1]);

		env.History.ShowDuplicates.Value = false;
		env.WaitForItems(1, 2);
		env.History.SelectedItem.Value.ShouldBe(env.History.Items[0]);
	}

	/// <summary>
	/// 読み直しや続きの読み込みが終わる前に並べ方を変えても、前の並べ方の結果が混ざらず、先頭から並べ直すことを検証します。
	/// </summary>
	/// <param name="refreshCount">続きを読み込む前に求める読み直しの回数。1 回目はすぐに始まり、2 回目は順番を待ちます。</param>
	[Theory]
	[InlineData(0)]
	[InlineData(1)]
	[InlineData(2)]
	public void ShowDuplicates_WhileLoadingMore_RestartsFromTop(int refreshCount) {
		const int total = ViewHistoryRepositoryViewModel.PageSize + 10;
		using var env = new TestEnvironment();
		env.Seed([.. Enumerable.Range(1, total).Select(x => (long)x)]);
		env.View([.. Enumerable.Range(1, total).Select(x => ((long)x, BaseTime.AddMinutes(x))), (total, BaseTime.AddDays(2))]);
		env.History.Show();
		env.WaitUntil(() => env.History.Items.Count == ViewHistoryRepositoryViewModel.PageSize);

		var changes = new HashSet<NotifyCollectionChangedAction>();
		// どの読み込みも終わらないうちに並べ方が変わる
		using (env.HoldReads()) {
			for (var i = 0; i < refreshCount; i++) {
				env.History.Show();
			}
			env.History.LoadMore();
			env.History.ShowDuplicates.Value = true;
			env.History.Items.Count.ShouldBe(0);
			env.History.Items.CollectionChanged += (_, e) => changes.Add(e.Action);
		}
		env.WaitForItems([total, .. Enumerable.Range(0, ViewHistoryRepositoryViewModel.PageSize - 1).Select(x => (long)(total - x))]);
		// 前の並べ方の結果が一時的にでも出ると、その項目を入れ替える通知が届く
		changes.ShouldBe([NotifyCollectionChangedAction.Reset]);
		env.History.LoadMore();
		env.WaitForItems([total, .. Enumerable.Range(0, total).Select(x => (long)(total - x))]);
	}

	/// <summary>
	/// 表示していない間は読み込まず、次に表示したときに最新になることを検証します。
	/// </summary>
	[Fact]
	public void Hide_StopsReadingUntilShownAgain() {
		using var env = new TestEnvironment();
		env.Seed(1, 2);
		env.View((1, BaseTime));
		FileNotifications.ViewHistoryRecorded.OnNext(Unit.Default);
		env.History.Items.Count.ShouldBe(0);
		// 読み込み終わるまでは、履歴がないという案内を出さない
		env.History.IsEmpty.Value.ShouldBeFalse();

		env.History.Show();
		env.WaitForItems(1);
		env.History.Hide();
		env.View((2, BaseTime.AddHours(1)));
		FileNotifications.ViewHistoryRecorded.OnNext(Unit.Default);
		env.Reload();
		env.History.Items.Select(x => x.MediaItemId).ShouldBe([1]);

		env.History.Show();
		env.WaitForItems(2, 1);
	}

	/// <summary>
	/// 読み直しが終わる前に画面から外れると、一覧は変わらず、次に表示したときに最新になることを検証します。
	/// </summary>
	/// <param name="refreshCount">画面から外れる前に求める読み直しの回数。1 回目はすぐに始まり、2 回目は順番を待ちます。</param>
	[Theory]
	[InlineData(1)]
	[InlineData(2)]
	public void Hide_WhileReading_KeepsItemsUntilShownAgain(int refreshCount) {
		using var env = new TestEnvironment();
		env.Seed(1, 2);
		env.View((1, BaseTime));
		env.History.Show();
		env.WaitForItems(1);

		env.View((2, BaseTime.AddHours(1)));
		// どの読み込みも終わらないうちに画面から外れる
		using (env.HoldReads()) {
			for (var i = 0; i < refreshCount; i++) {
				env.History.Show();
			}
			env.History.Hide();
		}
		env.Reload();
		env.History.Items.Select(x => x.MediaItemId).ShouldBe([1]);

		env.History.Show();
		env.WaitForItems(2, 1);
	}

	/// <summary>
	/// 登録を削除して検索し直すと一覧からも消え、履歴を消去すると案内が出て、記録がオフのときは案内の文が変わることを検証します。
	/// </summary>
	[Fact]
	public void Items_FollowRemovedFilesAndClearedHistory() {
		using var env = new TestEnvironment();
		env.Seed(1, 2);
		env.View((1, BaseTime), (2, BaseTime.AddHours(1)));
		env.History.Show();
		env.WaitForItems(2, 1);

		env.UpdateDatabase(db => db.MediaItems.Where(x => x.MediaItemId == 2).ExecuteDelete());
		env.Reload();
		env.WaitForItems(1);

		env.UpdateDatabase(db => db.MediaItemViewHistories.ExecuteDelete());
		FileNotifications.ViewHistoryCleared.OnNext(Unit.Default);
		env.WaitUntil(() => env.History.IsEmpty.Value);
		env.History.Items.Count.ShouldBe(0);

		env.History.EmptyDescription.Value.ShouldBe("ViewHistoryRepository_EmptyDescription");
		env.UiConfig.RecordViewHistory.Value = false;
		env.History.EmptyDescription.Value.ShouldBe("ViewHistoryRepository_RecordingDisabled");
	}

	/// <summary>
	/// ファイルを選ぶと、検索条件を変えずに詳細ペインの対象になり、中央の一覧にあるファイルは一覧の中でも選択されることを検証します。
	/// </summary>
	[Fact]
	public void Select_ShowsFileInDetailPane() {
		using var env = new TestEnvironment();
		env.Seed(1, 2, 3);
		env.View((1, BaseTime), (2, BaseTime.AddHours(1)));
		env.UpdateConditions(list => list.Add(new WordSearchCondition { Word = "2.jpg" }));
		env.WaitUntil(() => env.Library.Files.Count == 1);
		env.History.Show();
		env.WaitForItems(2, 1);

		// 中央の一覧にあるファイル
		env.History.Select(env.History.Items[0]);
		env.WaitForSelection(2);
		env.Library.SelectedFile.Value.ShouldBeSameAs(env.Library.Files[0]);
		env.Library.SelectedFiles.Value.ShouldBe([env.Library.Files[0]]);
		env.History.SelectedItem.Value.ShouldBe(env.History.Items[0]);

		// 検索条件に合わず、中央の一覧にないファイル
		env.History.Select(env.History.Items[1]);
		env.WaitForSelection(1);
		env.Library.SelectedFile.Value.ShouldBeNull();
		env.History.SelectedItem.Value.ShouldBe(env.History.Items[1]);
		env.Library.Files.Select(x => x.FileModel.Id).ShouldBe([2]);
		env.Library.SearchConditions.ShouldHaveSingleItem();

		// 開き直して並びが変わっても、選択したままにする
		env.View((1, BaseTime.AddHours(2)));
		FileNotifications.ViewHistoryRecorded.OnNext(Unit.Default);
		env.WaitForItems(1, 2);
		env.History.SelectedItem.Value.ShouldBe(env.History.Items[0]);

		// 中央の一覧で選び直すと、履歴の選択も移る
		env.Library.SelectedFiles.Value = [env.Library.Files[0]];
		env.History.SelectedItem.Value.ShouldBe(env.History.Items[1]);
		env.Library.SelectedFiles.Value = [];
		env.History.SelectedItem.Value.ShouldBeNull();
	}

	/// <summary>
	/// 中央の一覧にないファイルを選んでいる間に変えたカスタムプロパティの値は、値を読み込んでいるときだけ、そのファイルに反映することを検証します。
	/// </summary>
	/// <param name="isLoaded">値を読み込んでいるかどうか</param>
	[Theory]
	[InlineData(true)]
	[InlineData(false)]
	public void Select_FileOutsideList_FollowsCustomPropertyValues(bool isLoaded) {
		using var env = new TestEnvironment();
		env.Seed(1, 2);
		env.View((1, BaseTime));
		env.UpdateConditions(list => list.Add(new WordSearchCondition { Word = "2.jpg" }));
		env.WaitUntil(() => env.Library.Files.Count == 1);
		env.History.Show();
		env.WaitForItems(1);
		env.History.Select(env.History.Items[0]);
		env.WaitForSelection(1);
		var file = env.Library.SelectedFiles.Value[0].FileModel;
		file.CustomPropertyValues = isLoaded ? CustomPropertyValueSet.Empty : null;
		var changedCount = 0;
		using var subscription = file.Changed.Subscribe(_ => changedCount++);

		var values = new CustomPropertyValueSet([(5, CustomPropertyValue.FromNumber(100))]);
		FileNotifications.CustomPropertiesUpdated.OnNext(new Dictionary<long, CustomPropertyValueSet> { [1] = values });
		file.CustomPropertyValues.ShouldBe(isLoaded ? values : null);
		changedCount.ShouldBe(isLoaded ? 1 : 0);

		// ほかのファイルの値が変わっても、書き換えない
		FileNotifications.CustomPropertiesUpdated.OnNext(new Dictionary<long, CustomPropertyValueSet> { [2] = CustomPropertyValueSet.Empty });
		file.CustomPropertyValues.ShouldBe(isLoaded ? values : null);
		changedCount.ShouldBe(isLoaded ? 1 : 0);
	}

	/// <summary>
	/// ファイルを選んだ直後に別のファイルを選ぶと、後から選んだほうだけが残ることを検証します。
	/// </summary>
	[Fact]
	public void Select_KeepsLastSelection() {
		using var env = new TestEnvironment();
		env.Seed(1, 2, 3);
		env.View((1, BaseTime), (2, BaseTime.AddHours(1)));
		env.UpdateConditions(list => list.Add(new WordSearchCondition { Word = "2.jpg" }));
		env.WaitUntil(() => env.Library.Files.Count == 1);
		env.History.Show();
		env.WaitForItems(2, 1);

		env.History.Select(env.History.Items[1]);
		env.History.Select(env.History.Items[0]);
		env.WaitForSelection(2);
		Thread.Sleep(200);
		env.WaitForSelection(2);
	}

	/// <summary>
	/// 中央の一覧にないファイルも開けて、すでに登録がないファイルでは何もしないことを検証します。
	/// </summary>
	[Fact]
	public void OpenAsync_OpensUnlistedFile() {
		using var env = new TestEnvironment();
		env.Seed(1);
		env.View((1, BaseTime));
		env.History.Show();
		env.WaitForItems(1);
		var item = env.History.Items[0];

		// 実物のないファイルなので、開く処理まで進むと見つからないことが分かる
		var open = env.History.OpenAsync(item);
		env.WaitUntil(() => open.IsCompleted);
		open.Exception.ShouldNotBeNull().InnerException.ShouldBeOfType<FileNotFoundException>().FileName.ShouldBe(item.FilePath);

		env.UpdateDatabase(db => db.MediaItems.ExecuteDelete());
		open = env.History.OpenAsync(item);
		env.WaitUntil(() => open.IsCompleted);
		open.IsCompletedSuccessfully.ShouldBeTrue();
	}

	/// <summary>
	/// 「履歴」タブを、アプリと同じ DI の構成で動かす環境。
	/// </summary>
	private sealed class TestEnvironment : IDisposable {
		private readonly TestCultureScope _culture = new("ja-JP");
		private readonly ManualSynchronizationContext _uiThread = new();
		private readonly StubAppPathProvider _pathProvider = new();
		private readonly ServiceProvider _rootProvider;
		private readonly IServiceScope _scope;
		private readonly FileTestDbFactory _dbFactory;
		private readonly HoldableDbFactory _readDbFactory;

		/// <summary>
		/// 空のデータベースで準備します。
		/// </summary>
		public TestEnvironment() {
			// 一覧の検索と履歴の読み込みを同時に行うため、接続を共有しないファイルのデータベースを使う
			this._dbFactory = new FileTestDbFactory(Path.Combine(Directory.CreateDirectory(this._pathProvider.BaseDirectory).FullName, "history.db"));
			this._readDbFactory = new HoldableDbFactory(this._dbFactory);
			this.UpdateDatabase(db => db.Database.EnsureCreated());

			var strings = new Mock<IStringProvider>();
			strings.Setup(x => x.GetString(It.IsAny<string>())).Returns<string>(key => key);
			strings.Setup(x => x.GetString(It.IsAny<string>(), It.IsAny<object?[]>())).Returns<string, object?[]>((key, _) => key);

			var services = new ServiceCollection();
			services.AddLogging(builder => builder.SetMinimumLevel(LogLevel.None));
			global::MediaDeck.Composition.DIRegistration.AddGeneratedServices(services);
			global::MediaDeck.MediaItemTypes.DIRegistration.AddGeneratedServices(services);
			global::MediaDeck.Core.DIRegistration.AddGeneratedServices(services);
			global::MediaDeck.ViewModels.DIRegistration.AddGeneratedServices(services);
			global::MediaDeck.Store.DIRegistration.AddGeneratedServices(services);
			services.AddSingleton<IDbContextFactory<MediaDeckDbContext>>(this._readDbFactory);
			services.AddSingleton<IAppPathProvider>(this._pathProvider);
			services.AddSingleton(strings.Object);
			services.AddSingleton<IUiDispatcher>(new QueueUiDispatcher(this._uiThread));
			services.AddSingleton(new Mock<ILocationFactory>().Object);
			services.AddSingleton(new Mock<IFilePickerService>().Object);
			services.AddSingleton(new Mock<IClipboardService>().Object);
			services.AddTransient(_ => new Mock<IPdfDocumentOperator>().Object);

			this._rootProvider = services.BuildServiceProvider();
			this._scope = this._rootProvider.CreateScope();
			this._rootProvider.GetRequiredService<PathConfigModel>().ThumbnailFolderPath.Value = Path.Combine(this._pathProvider.BaseDirectory, "thumbs");
			this.TabState = this._scope.ServiceProvider.GetRequiredService<TabStateModel>();
			this.UiConfig = this._scope.ServiceProvider.GetRequiredService<UiConfigModel>();
			this.Library = this._scope.ServiceProvider.GetRequiredService<MediaContentLibraryViewModel>();
			this.History = this._scope.ServiceProvider.GetRequiredService<ViewHistoryRepositoryViewModel>();
		}

		/// <summary>タブの状態</summary>
		public TabStateModel TabState {
			get;
		}

		/// <summary>UI 設定</summary>
		public UiConfigModel UiConfig {
			get;
		}

		/// <summary>中央の一覧</summary>
		public MediaContentLibraryViewModel Library {
			get;
		}

		/// <summary>テスト対象の「履歴」タブ</summary>
		public ViewHistoryRepositoryViewModel History {
			get;
		}

		/// <inheritdoc />
		public void Dispose() {
			this._scope.Dispose();
			this._rootProvider.Dispose();
			this._uiThread.Dispose();
			this._culture.Dispose();
			this._pathProvider.Cleanup();
		}

		/// <summary>
		/// ファイルを登録します。
		/// </summary>
		/// <param name="ids">登録するファイルの ID</param>
		public void Seed(params long[] ids) {
			this.UpdateDatabase(db => {
				db.MediaItems.AddRange(ids.Select(id => TestMediaItems.Create(id, configure: (MediaItem x) => x.ThumbnailFileName = $"{id}.webp")));
				db.SaveChanges();
			});
		}

		/// <summary>
		/// ファイルを開いた記録を加えます。
		/// </summary>
		/// <param name="views">開いたファイルの ID と日時</param>
		public void View(params (long Id, DateTime ViewedTime)[] views) {
			this.UpdateDatabase(db => {
				db.MediaItemViewHistories.AddRange(views.Select(x => new MediaItemViewHistory {
					MediaItemId = x.Id,
					ViewedTime = x.ViewedTime,
					ViewSource = MediaViewSource.DetailViewer
				}));
				db.SaveChanges();
			});
		}

		/// <summary>
		/// データベースを直接書き換えます。
		/// </summary>
		/// <param name="update">書き換える処理</param>
		public void UpdateDatabase(Action<MediaDeckDbContext> update) {
			using var db = this._dbFactory.CreateDbContext();
			update(db);
		}

		/// <summary>
		/// 戻り値を破棄するまで、データベースの読み込みを終わらせないようにします。
		/// 読み込みは別のスレッドで行うため、止めておかないと、求めた直後に終わって一覧に反映されることがあります。
		/// </summary>
		/// <returns>破棄すると読み込みを再開するオブジェクト</returns>
		public IDisposable HoldReads() {
			return this._readDbFactory.Hold();
		}

		/// <summary>
		/// 検索条件を変えます。
		/// </summary>
		/// <param name="update">変える処理</param>
		public void UpdateConditions(Action<ObservableCollections.ObservableList<ISearchCondition>> update) {
			this.Library.SearchConditionNotificationDispatcher.UpdateRequest.OnNext(update);
		}

		/// <summary>
		/// 検索し直して、終わるまで待ちます。
		/// </summary>
		public void Reload() {
			var finished = false;
			using var subscription = this.Library.IsSearching.Skip(1).Where(x => !x).Subscribe(_ => finished = true);
			this.Library.Reload();
			this.WaitUntil(() => finished);
		}

		/// <summary>
		/// 履歴に、指定した ID のファイルがその順に並ぶまで待ちます。
		/// </summary>
		/// <param name="ids">ファイルの ID</param>
		public void WaitForItems(params long[] ids) {
			this.WaitUntil(() => this.History.Items.Select(x => x.MediaItemId).SequenceEqual(ids));
		}

		/// <summary>
		/// 指定した ID のファイルが選択されるまで待ちます。
		/// </summary>
		/// <param name="id">ファイルの ID</param>
		public void WaitForSelection(long id) {
			this.WaitUntil(() => this.Library.SelectedFiles.Value is [IMediaItemViewModel file] && file.FileModel.Id == id);
		}

		/// <summary>
		/// UI スレッドのキューを処理しながら、条件を満たすまで待ちます。
		/// </summary>
		/// <param name="condition">待つ条件</param>
		public void WaitUntil(Func<bool> condition) {
			SpinWait.SpinUntil(() => {
				this._uiThread.RunAll();
				return condition();
			}, TestTimeouts.Wait).ShouldBeTrue();
		}
	}

	/// <summary>
	/// 非同期での接続を、許可するまで待たせられるファクトリ。
	/// </summary>
	/// <param name="inner">実際に接続するファクトリ</param>
	private sealed class HoldableDbFactory(IDbContextFactory<MediaDeckDbContext> inner) : IDbContextFactory<MediaDeckDbContext> {
		private volatile Task _ready = Task.CompletedTask;

		/// <summary>
		/// 戻り値を破棄するまで、これから始まる非同期での接続を待たせます。
		/// </summary>
		/// <returns>破棄すると接続を再開するオブジェクト</returns>
		public IDisposable Hold() {
			var released = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
			this._ready = released.Task;
			return Disposable.Create(released.SetResult);
		}

		/// <inheritdoc />
		public MediaDeckDbContext CreateDbContext() {
			return inner.CreateDbContext();
		}

		/// <inheritdoc />
		public async Task<MediaDeckDbContext> CreateDbContextAsync(CancellationToken cancellationToken = default) {
			await this._ready.WaitAsync(cancellationToken).ConfigureAwait(false);
			return inner.CreateDbContext();
		}
	}
}