using MediaDeck.Composition.Database;
using MediaDeck.Composition.Interfaces;
using MediaDeck.Composition.Interfaces.Files;
using MediaDeck.Composition.Interfaces.Primitives;
using MediaDeck.Composition.Interfaces.Services;
using MediaDeck.Composition.Interfaces.Threading;
using MediaDeck.Composition.Stores.State.Model;
using MediaDeck.Composition.Tables;
using MediaDeck.Core.Models.Files;
using MediaDeck.Core.Models.Files.Calendar;
using MediaDeck.Core.Models.Files.SearchConditions;
using MediaDeck.Core.Models.Repositories;
using MediaDeck.Core.Models.Repositories.Objects;
using MediaDeck.Core.Primitives;
using MediaDeck.MediaItemTypes.Pdf.Models;
using MediaDeck.ViewModels.Panes.ViewerPanes;
using MediaDeck.ViewModels.Panes.ViewerPanes.Calendar;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Moq;
using R3;
using Shouldly;

namespace MediaDeck.Core.Tests.ViewModels.Panes.ViewerPanes;

/// <summary>
/// ビューアの結合テストに使う、アプリと同じ登録内容の DI コンテナと、UI スレッドの代わりのキューを持つテスト環境。
/// キューはテストの間だけ現在の同期コンテキストにするため、テストのメソッドの中で作って破棄します。
/// </summary>
internal sealed class ViewerTestEnvironment : IDisposable {
	private readonly TestCultureScope _culture = new("ja-JP");
	private readonly ManualSynchronizationContext _uiThread = new();
	private readonly StubAppPathProvider _pathProvider = new();
	private readonly IServiceScope _scope;
	private readonly FileTestDbFactory _dbFactory;

	/// <summary>今日を 2026 年 11 月 16 日として、指定したビューアを表示した状態で準備します。</summary>
	/// <param name="activeViewer">最初に表示するビューア。</param>
	public ViewerTestEnvironment(ViewerType activeViewer = ViewerType.Calendar) {
		// 一覧の検索とカレンダーの集計などを同時に行うため、接続を共有しないファイルのデータベースを使う
		this._dbFactory = new FileTestDbFactory(Path.Combine(Directory.CreateDirectory(this._pathProvider.BaseDirectory).FullName, "viewer.db"));
		using (var db = this._dbFactory.CreateDbContext()) {
			db.Database.EnsureCreated();
		}

		var services = new ServiceCollection();
		services.AddLogging(builder => builder.SetMinimumLevel(LogLevel.None));
		global::MediaDeck.Composition.DIRegistration.AddGeneratedServices(services);
		global::MediaDeck.MediaItemTypes.DIRegistration.AddGeneratedServices(services);
		global::MediaDeck.Core.DIRegistration.AddGeneratedServices(services);
		global::MediaDeck.ViewModels.DIRegistration.AddGeneratedServices(services);
		global::MediaDeck.Store.DIRegistration.AddGeneratedServices(services);
		services.AddSingleton<IDbContextFactory<MediaDeckDbContext>>(this._dbFactory);
		services.AddSingleton<IAppPathProvider>(this._pathProvider);
		services.AddSingleton(CreateStringProvider());
		services.AddSingleton<TimeProvider>(new FixedTimeProvider(new DateTime(2026, 11, 16, 9, 0, 0)));
		services.AddSingleton<IUiDispatcher>(new QueueUiDispatcher(this._uiThread));
		services.AddSingleton(CreateLocationFactory());
		services.AddSingleton(new Mock<IFilePickerService>().Object);
		services.AddSingleton(new Mock<IClipboardService>().Object);
		services.AddTransient(_ => new Mock<IPdfDocumentOperator>().Object);

		this.RootProvider = services.BuildServiceProvider();
		this._scope = this.RootProvider.CreateScope();
		this.TabState = this._scope.ServiceProvider.GetRequiredService<TabStateModel>();
		this.TabState.ViewerState.ActiveViewer.Value = activeViewer;
		this.ViewerSelector = this._scope.ServiceProvider.GetRequiredService<ViewerSelectorViewModel>();
		this.Library = this._scope.ServiceProvider.GetRequiredService<MediaContentLibrary>();
		this.Calendar = this.ViewerSelector.CalendarViewerViewModel;
	}

	/// <inheritdoc />
	public void Dispose() {
		this._scope.Dispose();
		this.RootProvider.Dispose();
		this._uiThread.Dispose();
		this._culture.Dispose();
		this._pathProvider.Cleanup();
	}

	/// <summary>アプリ全体の DI コンテナ</summary>
	public ServiceProvider RootProvider {
		get;
	}

	/// <summary>タブの状態</summary>
	public TabStateModel TabState {
		get;
	}

	/// <summary>検索結果の一覧</summary>
	public MediaContentLibrary Library {
		get;
	}

	/// <summary>ビューアの切り替え</summary>
	public ViewerSelectorViewModel ViewerSelector {
		get;
	}

	/// <summary>カレンダー</summary>
	public CalendarViewerViewModel Calendar {
		get;
	}

	/// <summary>選択中のファイル</summary>
	public MediaDeck.Composition.Interfaces.MediaItemTypes.ViewModels.IMediaItemViewModel[] SelectedFiles {
		get {
			return this.Calendar.MediaContentLibraryViewModel.SelectedFiles.Value;
		}
	}

	/// <summary>
	/// 検索条件に入っている期間を取得します。
	/// </summary>
	public CalendarPeriod?[] GetPeriods() {
		return this.Library.SearchConditions.OfType<CalendarPeriodSearchCondition>().Select(x => x.GetPeriod()).ToArray();
	}

	/// <summary>
	/// 表示中の月のマスを取得します。
	/// </summary>
	public CalendarDayCell GetCell(int day) {
		return this.Calendar.DayCells.Value.Single(x => x.Date?.Day == day);
	}

	/// <summary>
	/// 画面でマスを押したときと同じ通知を送ります。
	/// </summary>
	public void SelectDay(int day) {
		this.Calendar.ChangeSelectedCell(this.GetCell(day), this.Calendar.SelectedDayCell.Value);
	}

	/// <summary>
	/// 撮影日時を指定してファイルを登録します。作成日時はすべて 2020 年 5 月 1 日、大きさはすべて 32 × 16 にします。
	/// </summary>
	public void Seed(params (long Id, DateTime? TakenTime)[] items) {
		using var db = this._dbFactory.CreateDbContext();
		db.MediaItems.AddRange(items.Select(item => TestMediaItems.Create(item.Id, configure: (MediaItem x) => {
			x.TakenTime = item.TakenTime;
			x.CreationTime = new DateTime(2020, 5, 1);
			x.ThumbnailFileName = $"{item.Id}.webp";
			(x.Width, x.Height) = (32, 16);
		})));
		db.SaveChanges();
	}

	/// <summary>
	/// 緯度と経度を指定してファイルを登録します。
	/// </summary>
	public void SeedLocations(params (long Id, double Latitude, double Longitude)[] items) {
		using var db = this._dbFactory.CreateDbContext();
		var positions = new Dictionary<(double Latitude, double Longitude), MediaDeck.Composition.Tables.Position>();
		db.MediaItems.AddRange(items.Select(item => TestMediaItems.Create(item.Id, configure: (MediaItem x) => {
			var key = (item.Latitude, item.Longitude);
			if (!positions.TryGetValue(key, out var position)) {
				position = new Position { Latitude = item.Latitude, Longitude = item.Longitude };
				positions[key] = position;
			}
			x.Position = position;
		})));
		db.SaveChanges();
	}

	/// <summary>
	/// メディアのレコードをそのまま登録します。
	/// </summary>
	/// <param name="items">登録するレコード。</param>
	public void SeedItems(params MediaItem[] items) {
		using var db = this._dbFactory.CreateDbContext();
		db.MediaItems.AddRange(items);
		db.SaveChanges();
	}

	/// <summary>
	/// フォルダの一覧を差し替えます。
	/// </summary>
	/// <param name="folders">フォルダのパスとファイル数。</param>
	public void SetFolders(params (string Path, int Count)[] folders) {
		this._scope.ServiceProvider.GetRequiredService<FolderRepository>().RootFolder.Value =
			new FolderObject(null, string.Empty, [.. folders.Select(x => new ValueCountPair<string>(x.Path, x.Count))]);
	}

	/// <summary>
	/// UI スレッドのキューに溜まっている処理をすべて行います。
	/// </summary>
	public void RunPending() {
		this._uiThread.RunAll();
	}

	/// <summary>
	/// 検索条件を変えます。
	/// </summary>
	public void UpdateConditions(Action<ObservableCollections.ObservableList<ISearchCondition>> update) {
		this.Calendar.SearchConditionManagerViewModel.SearchConditionNotificationDispatcher.UpdateRequest.OnNext(update);
	}

	/// <summary>
	/// 検索し直して、一覧の読み込みと、カレンダーのマスの作り直しが終わるまで待ちます。
	/// </summary>
	public void Reload() {
		var cells = this.Calendar.DayCells.Value;
		this.Calendar.SearchConditionManagerViewModel.Reload();
		this.WaitUntil(() => !ReferenceEquals(this.Calendar.DayCells.Value, cells) && !this.Library.IsSearching.Value && this.Library.TotalCount.Value is not null);
	}

	/// <summary>
	/// カレンダーを表示していないときに検索し直して、一覧の読み込みが終わるまで待ちます。
	/// </summary>
	public void ReloadLibrary(int expectedCount) {
		this.Calendar.SearchConditionManagerViewModel.Reload();
		this.WaitUntil(() => !this.Library.IsSearching.Value && this.Library.TotalCount.Value == expectedCount);
	}

	/// <summary>
	/// 指定した月のマスが表示されるまで待ちます。
	/// </summary>
	public void WaitForCells(DateOnly month) {
		this.WaitUntil(() => this.Calendar.DayCells.Value.Any(x => x.Date == month));
	}

	/// <summary>
	/// 指定した ID のファイルが選択されるまで待ちます。
	/// </summary>
	public void WaitForSelection(params long[] ids) {
		this.WaitUntil(() => this.SelectedFiles.Select(x => x.FileModel.Id).Order().SequenceEqual(ids));
	}

	/// <summary>
	/// UI スレッドのキューを処理しながら、条件を満たすまで待ちます。
	/// </summary>
	public void WaitUntil(Func<bool> condition) {
		SpinWait.SpinUntil(() => {
			this._uiThread.RunAll();
			return condition();
		}, TestTimeouts.Wait).ShouldBeTrue();
	}

	/// <summary>
	/// 緯度と経度をそのまま返す位置を作るファクトリーを作ります。
	/// </summary>
	private static ILocationFactory CreateLocationFactory() {
		var factory = new Mock<ILocationFactory>();
		factory.Setup(x => x.Create(It.IsAny<double>(), It.IsAny<double>(), It.IsAny<double?>())).Returns<double, double, double?>((latitude, longitude, altitude) => {
			var location = new Mock<ILocation>();
			location.SetupGet(x => x.Latitude).Returns(latitude);
			location.SetupGet(x => x.Longitude).Returns(longitude);
			location.SetupGet(x => x.Altitude).Returns(altitude);
			return location.Object;
		});
		return factory.Object;
	}

	/// <summary>
	/// 引数を確認できるよう、キーと引数を並べた文字列を返すプロバイダーを作ります。
	/// </summary>
	private static IStringProvider CreateStringProvider() {
		var strings = new Mock<IStringProvider>();
		strings.Setup(x => x.GetString(It.IsAny<string>())).Returns<string>(key => key);
		strings.Setup(x => x.GetString(It.IsAny<string>(), It.IsAny<object?[]>())).Returns<string, object?[]>((key, args) => $"{key}[{string.Join("|", args)}]");
		strings.Setup(x => x.GetPluralString(It.IsAny<string>(), It.IsAny<long>(), It.IsAny<object?[]>())).Returns<string, long, object?[]>((key, _, args) => $"{key}[{string.Join("|", args)}]");
		return strings.Object;
	}

	/// <summary>
	/// 決まった日時を返す時計。
	/// </summary>
	/// <param name="localNow">現在の日時。</param>
	private sealed class FixedTimeProvider(DateTime localNow) : TimeProvider {
		/// <inheritdoc />
		public override TimeZoneInfo LocalTimeZone {
			get {
				return TimeZoneInfo.Utc;
			}
		}

		/// <inheritdoc />
		public override DateTimeOffset GetUtcNow() {
			return new DateTimeOffset(localNow, TimeSpan.Zero);
		}
	}
}