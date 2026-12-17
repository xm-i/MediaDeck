using MediaDeck.Common.Extensions;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces.Files;
using MediaDeck.Composition.Interfaces.Notifications;
using MediaDeck.Composition.Interfaces.Tags;
using MediaDeck.Composition.Interfaces.Threading;
using MediaDeck.Composition.Stores.State.Model;
using MediaDeck.Core.Models.Files;
using MediaDeck.Core.Models.Files.SearchConditions;
using MediaDeck.Core.Models.NotificationDispatcher;
using MediaDeck.Core.Models.Repositories;
using MediaDeck.Core.Models.Repositories.Objects;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using ObservableCollections;
using R3;
using Shouldly;

namespace MediaDeck.Core.Tests.Models.Files;

/// <summary>
/// <see cref="SearchNavigationHistory"/>（戻る・進むの履歴）の単体テスト。
/// </summary>
public sealed class SearchNavigationHistoryTests : IDisposable {
	private readonly SqliteTestDbFactory _dbFactory = new();
	private readonly ServiceProvider _serviceProvider;
	private readonly SearchConditionNotificationDispatcher _dispatcher = new();
	private readonly FolderRepository _folderRepository;
	private readonly SearchConditionManager _manager;
	private readonly SearchNavigationHistory _sut;

	/// <summary>
	/// <see cref="SearchNavigationHistoryTests"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	public SearchNavigationHistoryTests() {
		var services = new ServiceCollection();
		MediaDeck.Composition.DIRegistration.AddGeneratedServices(services);
		this._serviceProvider = services.BuildServiceProvider();
		var tabState = this._serviceProvider.GetRequiredService<TabStateModel>();

		var tagsManager = new Mock<ITagsManager>();
		tagsManager.Setup(x => x.Tags).Returns(new ObservableList<ITagModel>());

		var folderDispatcher = new Mock<ISearchConditionNotificationDispatcher>();
		folderDispatcher.Setup(x => x.UpdateRequest).Returns(new Subject<Action<ObservableList<ISearchCondition>>>());
		var uiDispatcher = new Mock<IUiDispatcher>();
		uiDispatcher.Setup(x => x.RunAsync(It.IsAny<Action>())).Returns<Action>(a => {
			a();
			return Task.CompletedTask;
		});
		this._folderRepository = new FolderRepository(this._dbFactory, folderDispatcher.Object, tabState, uiDispatcher.Object);
		this._folderRepository.RootFolder.Value = new FolderObject(null, "", []);

		this._manager = new SearchConditionManager(this._dispatcher, tagsManager.Object, this._folderRepository, tabState);
		this._sut = new SearchNavigationHistory(this._manager, this._dispatcher);
	}

	/// <summary>
	/// テストで使用したリソースを解放します。
	/// </summary>
	public void Dispose() {
		this._sut.Dispose();
		this._manager.Dispose();
		this._folderRepository.Dispose();
		this._dispatcher.Dispose();
		this._serviceProvider.Dispose();
		this._dbFactory.Dispose();
	}

	/// <summary>
	/// 現在の検索条件の内容を、比較しやすい文字列の並びで取得します。
	/// </summary>
	/// <returns>各条件の表示テキスト。</returns>
	private string[] CurrentConditionTexts() {
		return [.. this._manager.SearchConditions.Select(x => x.DisplayText)];
	}

	/// <summary>
	/// フォルダを選んだときと同じ書き換え（場所の条件の置き換え）を依頼します。
	/// </summary>
	/// <param name="folderPath">選ぶフォルダのパス。</param>
	private void SelectFolder(string folderPath) {
		this._dispatcher.UpdateRequest.OnNext(list => {
			list.RemoveRange(list.Where(x => x is IRepositorySearchCondition));
			list.Add(new FolderSearchCondition { FolderPath = folderPath, IncludeSubDirectories = true });
		});
	}

	/// <summary>
	/// 最初は戻ることも進むこともできないことを確認します。
	/// </summary>
	[Fact]
	public void Initially_CannotGoBackOrForward() {
		this._sut.Count.ShouldBe(1);
		this._sut.CanGoBack.CurrentValue.ShouldBeFalse();
		this._sut.CanGoForward.CurrentValue.ShouldBeFalse();
	}

	/// <summary>
	/// 検索条件を変えると履歴に積まれ、戻る・進むでその時点の条件に戻ることを確認します。
	/// </summary>
	[Fact]
	public void GoBackAndForward_RestoresRecordedConditions() {
		this.SelectFolder(@"C:\a");
		this._dispatcher.AddRequest.OnNext(new WordSearchCondition { Word = "cat" });

		this._sut.Count.ShouldBe(3);
		this._sut.CanGoBack.CurrentValue.ShouldBeTrue();

		this._sut.GoBack();
		this.CurrentConditionTexts().ShouldBe([@"Folder=C:\a&IncludeSubFolders"]);
		this._sut.CanGoForward.CurrentValue.ShouldBeTrue();

		this._sut.GoBack();
		this._manager.SearchConditions.ShouldBeEmpty();
		this._sut.CanGoBack.CurrentValue.ShouldBeFalse();

		this._sut.GoForward();
		this._sut.GoForward();
		this.CurrentConditionTexts().ShouldBe([@"Folder=C:\a&IncludeSubFolders", "Word=cat"]);
		this._sut.CanGoForward.CurrentValue.ShouldBeFalse();
		// 戻る・進む自体は履歴を増やさない
		this._sut.Count.ShouldBe(3);
	}

	/// <summary>
	/// 戻ったあとに別の操作をすると、その先の履歴が捨てられることを確認します。
	/// </summary>
	[Fact]
	public void NewChangeAfterGoBack_DiscardsForwardHistory() {
		this.SelectFolder(@"C:\a");
		this.SelectFolder(@"C:\b");
		this._sut.GoBack();

		this.SelectFolder(@"C:\c");

		this._sut.CanGoForward.CurrentValue.ShouldBeFalse();
		this._sut.Count.ShouldBe(3);
		this._sut.GoBack();
		this.CurrentConditionTexts().ShouldBe([@"Folder=C:\a&IncludeSubFolders"]);
	}

	/// <summary>
	/// 同じフォルダを選び直すなど、条件が変わらない操作は履歴に積まないことを確認します。
	/// </summary>
	[Fact]
	public void SameConditions_AreNotRecorded() {
		this.SelectFolder(@"C:\a");
		this.SelectFolder(@"C:\a");

		this._sut.Count.ShouldBe(2);
	}

	/// <summary>
	/// 検索欄のサジェストから選んだ条件（リストへ直接追加されたあとに変更通知が来る）も履歴に積まれることを確認します。
	/// </summary>
	[Fact]
	public void SearchConditionChanged_AfterDirectAdd_IsRecorded() {
		this._manager.SearchConditions.Add(new WordSearchCondition { Word = "dog" });
		this._dispatcher.SearchConditionChanged.OnNext(Unit.Default);

		this._sut.Count.ShouldBe(2);
		this._sut.GoBack();
		this._manager.SearchConditions.ShouldBeEmpty();
	}

	/// <summary>
	/// 比較条件を設定する前のプロパティ条件は履歴に積まず、確定したときに 1 件だけ積むことを確認します。
	/// </summary>
	[Fact]
	public void UnconfiguredPropertyCondition_IsNotRecorded() {
		var stub = new PropertySearchCondition { PropertyName = "Rate" };
		this._manager.SearchConditions.Add(stub);
		this._dispatcher.SearchConditionChanged.OnNext(Unit.Default);
		this._sut.Count.ShouldBe(1);

		this._dispatcher.UpdateRequest.OnNext(list => {
			var index = list.IndexOf(stub);
			list.RemoveAt(index);
			list.Insert(index, new PropertySearchCondition { PropertyName = "Rate", Operator = SearchTypeComparison.GreaterThanOrEqual, Value = "3", IsConfigured = true });
		});

		this._sut.Count.ShouldBe(2);
	}

	/// <summary>
	/// 比較条件を設定する前のメタデータ条件は履歴に積まず、確定したときに 1 件だけ積むことを確認します。
	/// </summary>
	[Fact]
	public void UnconfiguredMetadataCondition_IsNotRecorded() {
		var stub = new MetadataSearchCondition();
		this._manager.SearchConditions.Add(stub);
		this._dispatcher.SearchConditionChanged.OnNext(Unit.Default);
		this._sut.Count.ShouldBe(1);

		this._dispatcher.UpdateRequest.OnNext(list => {
			var index = list.IndexOf(stub);
			list.RemoveAt(index);
			list.Insert(index, new MetadataSearchCondition {
				Key = "Exif IFD0/Make",
				Operator = SearchTypeComparison.Equal,
				Value = "Canon",
				IsConfigured = true,
			});
		});

		this._sut.Count.ShouldBe(2);
	}

	/// <summary>
	/// 自動書き換え（リネームへの追従など）は履歴に積まず、現在の履歴の内容だけを置き換えることを確認します。
	/// </summary>
	[Fact]
	public void RewriteRequest_ReplacesCurrentEntryWithoutRecording() {
		this.SelectFolder(@"C:\a");
		this._dispatcher.RewriteRequest.OnNext(list => {
			list.Clear();
			list.Add(new WordSearchCondition { Word = "rewritten" });
		});

		this._sut.Count.ShouldBe(2);
		this._sut.GoBack();
		this._sut.GoForward();
		this.CurrentConditionTexts().ShouldBe(["Word=rewritten"]);
	}

	/// <summary>
	/// 履歴は最大件数を超えると古いものから捨てられることを確認します。
	/// </summary>
	[Fact]
	public void History_IsCappedAtMaxEntries() {
		for (var i = 0; i < SearchNavigationHistory.MaxEntries + 10; i++) {
			this.SelectFolder($@"C:\{i}");
		}

		this._sut.Count.ShouldBe(SearchNavigationHistory.MaxEntries);
		this._sut.CurrentIndex.ShouldBe(SearchNavigationHistory.MaxEntries - 1);
		for (var i = 0; i < SearchNavigationHistory.MaxEntries - 1; i++) {
			this._sut.GoBack();
		}
		this._sut.CanGoBack.CurrentValue.ShouldBeFalse();
		this.CurrentConditionTexts().ShouldBe([@"Folder=C:\10&IncludeSubFolders"]);
	}

	/// <summary>
	/// 戻る・進むのとき、その履歴で選んでいたアイテムの ID が通知されることを確認します。
	/// </summary>
	[Fact]
	public void Navigated_NotifiesSelectionOfThatEntry() {
		var notified = new List<long?>();
		using var subscription = this._sut.Navigated.Subscribe(notified.Add);
		this._sut.UpdateCurrentSelection(10);
		this.SelectFolder(@"C:\a");
		this._sut.UpdateCurrentSelection(20);

		this._sut.GoBack();
		this._sut.GoForward();

		notified.ShouldBe([10, 20]);
	}

	/// <summary>
	/// アルバムのリネーム・削除が、現在以外の履歴にも反映されることを確認します。
	/// 削除で同じ内容になった隣り合う履歴は 1 件にまとめます。
	/// </summary>
	[Fact]
	public void AlbumPathChanged_RewritesAllEntries() {
		this._dispatcher.UpdateRequest.OnNext(list => list.Add(new AlbumSearchCondition { AlbumPath = "NavHistoryTrip/Day1" }));
		this._dispatcher.UpdateRequest.OnNext(list => list.Add(new AlbumSearchCondition { AlbumPath = "NavHistoryOld" }));
		this.SelectFolder(@"C:\a");

		AlbumNotifications.AlbumPathChanged.OnNext(new AlbumPathChange("NavHistoryTrip", "NavHistoryJourney"));
		AlbumNotifications.AlbumPathChanged.OnNext(new AlbumPathChange("NavHistoryOld", null));

		// [空] [Journey/Day1] [Journey/Day1]（Old の削除で重複） [Folder] → 重複がまとまって 3 件。
		// アルバムの通知はアプリ全体で共有されるため、並行して動く他のテストと重ならない名前を使う
		this._sut.Count.ShouldBe(3);
		this._sut.GoBack();
		this.CurrentConditionTexts().ShouldBe(["Album=NavHistoryJourney/Day1"]);
	}
}