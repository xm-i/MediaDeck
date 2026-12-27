using MediaDeck.Composition.Database;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces;
using MediaDeck.Composition.Interfaces.Notifications;
using MediaDeck.Composition.Interfaces.Primitives;
using MediaDeck.Composition.Interfaces.Services;
using MediaDeck.Composition.Interfaces.Threading;
using MediaDeck.Composition.Objects;
using MediaDeck.Core.Models.Files;
using MediaDeck.Core.Models.Files.SearchConditions;
using MediaDeck.Core.Models.NotificationDispatcher;
using MediaDeck.Core.Models.Repositories;
using MediaDeck.Core.Services.Logging;
using MediaDeck.MediaItemTypes.Pdf.Models;
using MediaDeck.ViewModels.Panes.ViewerPanes;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Moq;
using R3;
using Shouldly;

namespace MediaDeck.Core.Tests.ViewModels.Panes.ViewerPanes;

/// <summary>
/// <see cref="SearchConditionManagerViewModel"/> のスマートアルバム保存機能の単体テスト。
/// </summary>
[Collection(FileNotificationsCollection.Name)]
public sealed class SearchConditionManagerViewModelSmartAlbumTests : IDisposable {
	private readonly SynchronizationContext? _originalSyncContext;
	private readonly InlineSynchronizationContext _syncContext;

	/// <summary>
	/// テスト用の同期コンテキストを初期化します。
	/// </summary>
	public SearchConditionManagerViewModelSmartAlbumTests() {
		this._originalSyncContext = SynchronizationContext.Current;
		this._syncContext = new InlineSynchronizationContext();
		SynchronizationContext.SetSynchronizationContext(this._syncContext);
	}

	/// <summary>
	/// 同期コンテキストを元の状態へ復元します。
	/// </summary>
	public void Dispose() {
		SynchronizationContext.SetSynchronizationContext(this._originalSyncContext);
	}

	/// <summary>
	/// <see cref="SearchConditionManagerViewModel.HasSearchConditionsToSave"/> が
	/// 条件追加・クリア・フォルダのみ・未確定スタブ・OR 行追加に応じて正しく遷移することを検証します。
	/// </summary>
	[Fact]
	public void HasSearchConditionsToSave_TracksConditionState() {
		using var env = new TestEnvironment();
		var manager = env.GetService<SearchConditionManagerViewModel>();
		var dispatcher = env.GetService<ISearchConditionNotificationDispatcher>();
		var conditions = env.GetService<MediaContentLibrary>().SearchConditions;

		manager.HasSearchConditionsToSave.Value.ShouldBeFalse();

		// 条件が空のまま OR 行を追加しても保存不可のまま
		manager.AddOrRow();
		manager.HasSearchConditionsToSave.Value.ShouldBeFalse();

		// 単語条件を追加すると保存可能になり、クリアすると保存不可に戻る
		manager.AddWordCondition("cat");
		manager.HasSearchConditionsToSave.Value.ShouldBeTrue();
		manager.ClearConditionsCommand.Execute(Unit.Default);
		manager.HasSearchConditionsToSave.Value.ShouldBeFalse();

		// フォルダ条件のみの場合、HasRemovableConditions は false でも保存可能になる
		dispatcher.UpdateRequest.OnNext(list => {
			list.Add(new FolderSearchCondition { FolderPath = Path.Combine("media", "photos") });
		});
		manager.HasRemovableConditions.Value.ShouldBeFalse();
		manager.HasSearchConditionsToSave.Value.ShouldBeTrue();

		// 未確定のプロパティ・メタデータスタブのみでは保存不可
		var propertyStub = new PropertySearchCondition { PropertyName = "Rate", IsConfigured = false };
		var metadataStub = new MetadataSearchCondition { IsConfigured = false };
		dispatcher.UpdateRequest.OnNext(list => {
			list.Clear();
			list.Add(propertyStub);
			list.Add(metadataStub);
		});
		manager.HasSearchConditionsToSave.Value.ShouldBeFalse();

		// プロパティ条件を確定すると保存可能になる
		manager.ConfigurePropertyCondition(propertyStub, "Rate", SearchTypeComparison.GreaterThanOrEqual, "4");
		manager.HasSearchConditionsToSave.Value.ShouldBeTrue();
		conditions.OfType<PropertySearchCondition>().Any(x => x.IsConfigured).ShouldBeTrue();
	}

	/// <summary>
	/// 検索条件が空の場合に <see cref="SearchConditionManagerViewModel.SaveCurrentSearchAsSmartAlbumAsync"/> が
	/// <see cref="SmartAlbumSaveResult.NoConditions"/> を返し、DB 書き込みや成功通知を行わないことを検証します。
	/// </summary>
	[Fact]
	public async Task SaveCurrentSearchAsSmartAlbumAsync_WhenEmpty_ReturnsNoConditionsWithoutSavingOrNotifying() {
		using var env = new TestEnvironment();
		var manager = env.GetService<SearchConditionManagerViewModel>();
		var albumRepository = env.GetService<AlbumRepository>();
		var notifications = env.CaptureNotifications();

		var result = await manager.SaveCurrentSearchAsSmartAlbumAsync("Smart/Empty");

		result.ShouldBe(SmartAlbumSaveResult.NoConditions);
		(await albumRepository.GetSmartAlbumConditionsAsync("Smart/Empty")).ShouldBeNull();
		notifications.ShouldBeEmpty();
	}

	/// <summary>
	/// OR 行を含む複数条件を保存すると、DB とツリーへ反映され、対象ウィンドウ宛の成功通知が送信されることを検証します。
	/// </summary>
	[Fact]
	public async Task SaveCurrentSearchAsSmartAlbumAsync_SavesOrConditionsUpdatesTreeAndNotifiesTargetWindow() {
		using var env = new TestEnvironment();
		var manager = env.GetService<SearchConditionManagerViewModel>();
		var albumRepository = env.GetService<AlbumRepository>();
		var notifications = env.CaptureNotifications();

		manager.AddWordCondition("cat");
		var secondRow = manager.AddOrRow();
		manager.AddWordCondition("dog", secondRow);

		var result = await manager.SaveCurrentSearchAsSmartAlbumAsync(@"  Smart\Pets  ");

		result.ShouldBe(SmartAlbumSaveResult.Created);

		var saved = await albumRepository.GetSmartAlbumConditionsAsync("Smart/Pets");
		saved.ShouldNotBeNull();
		saved.Count.ShouldBe(3);
		saved[0].ShouldBeOfType<WordSearchCondition>().Word.ShouldBe("cat");
		saved[1].ShouldBeOfType<OrSeparatorSearchCondition>();
		saved[2].ShouldBeOfType<WordSearchCondition>().Word.ShouldBe("dog");

		var smart = albumRepository.RootAlbum.Value.ChildAlbums.ShouldHaveSingleItem();
		smart.AlbumPath.ShouldBe("Smart/Pets");
		smart.IsSmart.ShouldBeTrue();

		var notification = notifications.ShouldHaveSingleItem();
		notification.Severity.ShouldBe(NotificationSeverity.Success);
		notification.TargetWindowId.ShouldBe(env.WindowId);
		notification.Message.ShouldBe("AlbumRepository_SmartAlbumSaved");
	}

	/// <summary>
	/// 既に同じパスのアルバムが存在する場合に <see cref="SmartAlbumSaveResult.DuplicatePath"/> を返し、成功通知を送信しないことを検証します。
	/// </summary>
	[Fact]
	public async Task SaveCurrentSearchAsSmartAlbumAsync_WhenDuplicatePath_ReturnsDuplicatePathWithoutNotifying() {
		using var env = new TestEnvironment();
		var manager = env.GetService<SearchConditionManagerViewModel>();
		var albumRepository = env.GetService<AlbumRepository>();
		await albumRepository.GetOrCreateAsync("Smart/Existing");

		manager.AddWordCondition("cat");
		var notifications = env.CaptureNotifications();

		var result = await manager.SaveCurrentSearchAsSmartAlbumAsync("Smart/Existing");

		result.ShouldBe(SmartAlbumSaveResult.DuplicatePath);
		notifications.ShouldBeEmpty();
	}

	/// <summary>
	/// 未確定スタブと孤立した OR 区切りが混在している場合に、それらを除外・正規化して保存することを検証します。
	/// </summary>
	[Fact]
	public async Task SaveCurrentSearchAsSmartAlbumAsync_ExcludesUnconfiguredStubsAndNormalizesSeparators() {
		using var env = new TestEnvironment();
		var manager = env.GetService<SearchConditionManagerViewModel>();
		var dispatcher = env.GetService<ISearchConditionNotificationDispatcher>();
		var albumRepository = env.GetService<AlbumRepository>();

		dispatcher.UpdateRequest.OnNext(list => {
			list.Add(new PropertySearchCondition { PropertyName = "Rate", IsConfigured = false });
			list.Add(new OrSeparatorSearchCondition());
			list.Add(new WordSearchCondition { Word = "cat" });
			list.Add(new OrSeparatorSearchCondition());
			list.Add(new MetadataSearchCondition { IsConfigured = false });
		});

		var result = await manager.SaveCurrentSearchAsSmartAlbumAsync("Smart/Filtered");

		result.ShouldBe(SmartAlbumSaveResult.Created);
		var saved = await albumRepository.GetSmartAlbumConditionsAsync("Smart/Filtered");
		saved.ShouldNotBeNull();
		saved.ShouldHaveSingleItem().ShouldBeOfType<WordSearchCondition>().Word.ShouldBe("cat");
	}

	/// <summary>
	/// 行 ViewModel が親の <see cref="SearchConditionManagerViewModel.HasSearchConditionsToSave"/> を共有し、
	/// 2 行目の OR 行を追加・削除してもプロパティが破棄されずに連動し続けることを検証します。
	/// </summary>
	[Fact]
	public void HasSearchConditionsToSave_IsSharedWithRowsAndSurvivesRemovingOrRow() {
		using var env = new TestEnvironment();
		var manager = env.GetService<SearchConditionManagerViewModel>();

		manager.Rows.Count.ShouldBe(1);
		manager.Rows[0].HasSearchConditionsToSave.ShouldBeSameAs(manager.HasSearchConditionsToSave);
		manager.Rows[0].HasSearchConditionsToSave.Value.ShouldBeFalse();

		manager.AddWordCondition("cat");
		var secondRow = manager.AddOrRow();
		manager.AddWordCondition("dog", secondRow);

		manager.Rows.Count.ShouldBe(2);
		manager.Rows[1].HasSearchConditionsToSave.ShouldBeSameAs(manager.HasSearchConditionsToSave);
		manager.Rows[0].HasSearchConditionsToSave.Value.ShouldBeTrue();

		manager.RemoveRow(manager.Rows[1]);
		manager.Rows.Count.ShouldBe(1);

		// 2 行目を破棄した後も親の HasSearchConditionsToSave は有効のまま状態遷移に追従する
		manager.ClearConditionsCommand.Execute(Unit.Default);
		manager.Rows[0].HasSearchConditionsToSave.Value.ShouldBeFalse();
		manager.AddWordCondition("bird");
		manager.Rows[0].HasSearchConditionsToSave.Value.ShouldBeTrue();
	}

	private sealed class TestEnvironment : IDisposable {
		private readonly SqliteTestDbFactory _dbFactory = new();
		private readonly StubAppPathProvider _pathProvider = new();
		private readonly ServiceProvider _rootProvider;
		private readonly IServiceScope _scope;
		private readonly CompositeDisposable _disposables = new();

		public TestEnvironment() {
			var services = new ServiceCollection();
			services.AddLogging(builder => builder.SetMinimumLevel(LogLevel.None));

			global::MediaDeck.Composition.DIRegistration.AddGeneratedServices(services);
			global::MediaDeck.MediaItemTypes.DIRegistration.AddGeneratedServices(services);
			global::MediaDeck.Core.DIRegistration.AddGeneratedServices(services);
			global::MediaDeck.ViewModels.DIRegistration.AddGeneratedServices(services);
			global::MediaDeck.Store.DIRegistration.AddGeneratedServices(services);

			services.AddSingleton<IDbContextFactory<MediaDeckDbContext>>(this._dbFactory);
			services.AddSingleton<IAppPathProvider>(this._pathProvider);
			services.AddSingleton<IStringProvider, StubStringProvider>();

			var uiDispatcherMock = new Mock<IUiDispatcher>();
			uiDispatcherMock.Setup(x => x.RunAsync(It.IsAny<Action>())).Returns<Action>(a => {
				a();
				return Task.CompletedTask;
			});
			uiDispatcherMock.Setup(x => x.RunAsync(It.IsAny<Func<Task>>())).Returns<Func<Task>>(async a => await a());
			services.AddSingleton(uiDispatcherMock.Object);

			services.AddSingleton(new Mock<ILocationFactory>().Object);

			var appEnvMock = new Mock<IAppEnvironmentService>();
			appEnvMock.Setup(x => x.IsUnpackaged).Returns(true);
			services.AddSingleton(appEnvMock.Object);

			var appUpdateMock = new Mock<IAppUpdateService>();
			appUpdateMock.Setup(x => x.AvailableUpdate).Returns(new ReactiveProperty<AppUpdateInfo?>(null));
			services.AddSingleton(appUpdateMock.Object);

			services.AddSingleton(new Mock<IFilePickerService>().Object);
			services.AddSingleton(new Mock<IClipboardService>().Object);
			services.AddSingleton<IAppLogBuffer>(_ => new AppLogBuffer());
			services.AddTransient(_ => new Mock<IPdfDocumentOperator>().Object);

			this._rootProvider = services.BuildServiceProvider();
			this._scope = this._rootProvider.CreateScope();

			var notificationContext = this._scope.ServiceProvider.GetRequiredService<NotificationContextProvider>();
			notificationContext.TargetWindowIdResolver = () => this.WindowId;
		}

		public Guid WindowId {
			get;
		} = Guid.NewGuid();

		public T GetService<T>() where T : notnull {
			return this._scope.ServiceProvider.GetRequiredService<T>();
		}

		public List<AppNotification> CaptureNotifications() {
			var notifications = new List<AppNotification>();
			var dispatcher = this._rootProvider.GetRequiredService<AppNotificationDispatcher>();
			dispatcher.Notify.Subscribe(notifications.Add).AddTo(this._disposables);
			return notifications;
		}

		public void Dispose() {
			this._disposables.Dispose();
			this._scope.Dispose();
			this._rootProvider.Dispose();
			this._dbFactory.Dispose();
			this._pathProvider.Cleanup();
		}
	}

	private sealed class InlineSynchronizationContext : SynchronizationContext {
		public override void Post(SendOrPostCallback d, object? state) {
			d(state);
		}

		public override void Send(SendOrPostCallback d, object? state) {
			d(state);
		}
	}
}