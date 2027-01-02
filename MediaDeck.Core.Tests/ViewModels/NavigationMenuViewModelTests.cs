using MediaDeck.Composition.Database;
using MediaDeck.Composition.Interfaces.Services;
using MediaDeck.Composition.Objects;
using MediaDeck.Composition.Stores.Config.Model;
using MediaDeck.Core.Services.FileChangeMonitor;
using MediaDeck.ViewModels;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using R3;
using Shouldly;

namespace MediaDeck.Core.Tests.ViewModels;

/// <summary>
/// <see cref="NavigationMenuViewModel"/> の単体テストクラス。
/// </summary>
public sealed class NavigationMenuViewModelTests : IDisposable {
	private readonly SynchronizationContext? _previousSyncContext;
	private readonly InlineSynchronizationContext _syncContext;

	/// <summary>
	/// <see cref="NavigationMenuViewModelTests"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	public NavigationMenuViewModelTests() {
		this._previousSyncContext = SynchronizationContext.Current;
		this._syncContext = new InlineSynchronizationContext();
		SynchronizationContext.SetSynchronizationContext(this._syncContext);
	}

	/// <summary>
	/// テスト終了時に同期コンテキストを元の状態へ復元します。
	/// </summary>
	public void Dispose() {
		SynchronizationContext.SetSynchronizationContext(this._previousSyncContext);
	}

	/// <summary>
	/// 未処理ファイル変更の件数が 0 件 → 1 件 → 2 件 → 0 件と変化したときに、
	/// <see cref="NavigationMenuViewModel.HasUnprocessedChanges"/>・
	/// <see cref="NavigationMenuViewModel.UnprocessedChangesCount"/>・
	/// <see cref="NavigationMenuViewModel.SyncNotificationLabel"/> が追従することを検証します。
	/// </summary>
	[Fact]
	public void UnprocessedChanges_WhenCountChanges_UpdatesNotificationProperties() {
		// Arrange
		using var disposables = new CompositeDisposable();
		var harness = new NavigationMenuTestHarness(disposables);
		var vm = harness.CreateViewModel().AddTo(disposables);

		vm.HasUnprocessedChanges.Value.ShouldBeFalse();
		vm.UnprocessedChangesCount.Value.ShouldBe(0);
		vm.SyncNotificationBadgeValue.Value.ShouldBe(-1);
		vm.SyncNotificationLabel.Value.ShouldBe(string.Empty);

		// Act & Assert: 1 件追加
		var first = new FileChangeItem { NewPath = Path.Combine("photos", "a.jpg") };
		harness.Tracker.UnprocessedChanges.Add(first);
		vm.HasUnprocessedChanges.Value.ShouldBeTrue();
		vm.UnprocessedChangesCount.Value.ShouldBe(1);
		vm.SyncNotificationBadgeValue.Value.ShouldBe(1);
		vm.SyncNotificationLabel.Value.ShouldBe("NavMenu_SyncNotificationFormat");

		// Act & Assert: 2 件目追加
		var second = new FileChangeItem { NewPath = Path.Combine("photos", "b.jpg") };
		harness.Tracker.UnprocessedChanges.Add(second);
		vm.HasUnprocessedChanges.Value.ShouldBeTrue();
		vm.UnprocessedChangesCount.Value.ShouldBe(2);
		vm.SyncNotificationBadgeValue.Value.ShouldBe(2);
		vm.SyncNotificationLabel.Value.ShouldBe("NavMenu_SyncNotificationFormat");

		// Act & Assert: すべて削除して 0 件
		harness.Tracker.UnprocessedChanges.Clear();
		vm.HasUnprocessedChanges.Value.ShouldBeFalse();
		vm.UnprocessedChangesCount.Value.ShouldBe(0);
		vm.SyncNotificationBadgeValue.Value.ShouldBe(-1);
		vm.SyncNotificationLabel.Value.ShouldBe(string.Empty);
	}

	/// <summary>
	/// 未処理ファイル変更件数が 0 件・1 件・99 件・100 件・1000 件・99 件と変化したときに、
	/// <see cref="NavigationMenuViewModel.SyncNotificationBadgeValue"/> が 99 件まで数値、100 件以上で <c>-1</c>（アイコン表示）になり、
	/// <see cref="NavigationMenuViewModel.UnprocessedChangesCount"/> は常に実件数を保持することを検証します。
	/// </summary>
	[Fact]
	public void UnprocessedChanges_WhenCountExceedsMaxBadgeValue_UsesIconBadgeWhileKeepingActualCount() {
		// Arrange
		using var disposables = new CompositeDisposable();
		var harness = new NavigationMenuTestHarness(disposables);
		var vm = harness.CreateViewModel().AddTo(disposables);

		vm.UnprocessedChangesCount.Value.ShouldBe(0);
		vm.SyncNotificationBadgeValue.Value.ShouldBe(-1);

		// 1 件
		harness.Tracker.UnprocessedChanges.Add(new FileChangeItem { NewPath = Path.Combine("photos", "0.jpg") });
		vm.UnprocessedChangesCount.Value.ShouldBe(1);
		vm.SyncNotificationBadgeValue.Value.ShouldBe(1);

		// 99 件（数値表示の上限）
		harness.Tracker.UnprocessedChanges.AddRange(CreateItems(1, 98));
		vm.UnprocessedChangesCount.Value.ShouldBe(NavigationMenuViewModel.MaxBadgeValue);
		vm.SyncNotificationBadgeValue.Value.ShouldBe(NavigationMenuViewModel.MaxBadgeValue);

		// 100 件（3 桁は -1 でアイコン表示）
		harness.Tracker.UnprocessedChanges.Add(new FileChangeItem { NewPath = Path.Combine("photos", "99.jpg") });
		vm.UnprocessedChangesCount.Value.ShouldBe(100);
		vm.SyncNotificationBadgeValue.Value.ShouldBe(-1);

		// 1000 件（4 桁も -1 でアイコン表示）
		harness.Tracker.UnprocessedChanges.AddRange(CreateItems(100, 900));
		vm.UnprocessedChangesCount.Value.ShouldBe(1000);
		vm.SyncNotificationBadgeValue.Value.ShouldBe(-1);

		// 99 件へ減少すると再び数値表示に戻る
		harness.Tracker.UnprocessedChanges.RemoveRange(99, 901);
		vm.UnprocessedChangesCount.Value.ShouldBe(NavigationMenuViewModel.MaxBadgeValue);
		vm.SyncNotificationBadgeValue.Value.ShouldBe(NavigationMenuViewModel.MaxBadgeValue);
	}

	private static List<FileChangeItem> CreateItems(int startIndex, int count) {
		return [.. Enumerable.Range(startIndex, count).Select(i => new FileChangeItem { NewPath = Path.Combine("photos", $"{i}.jpg") })];
	}

	/// <summary>
	/// 生成時点で未処理ファイル変更が既に存在する場合にも初期値へ反映されることを検証します。
	/// </summary>
	[Fact]
	public void Constructor_WithExistingUnprocessedChanges_ReflectsInitialCount() {
		// Arrange
		using var disposables = new CompositeDisposable();
		var harness = new NavigationMenuTestHarness(disposables);
		harness.Tracker.UnprocessedChanges.Add(new FileChangeItem { NewPath = Path.Combine("photos", "a.jpg") });
		harness.Tracker.UnprocessedChanges.Add(new FileChangeItem { NewPath = Path.Combine("photos", "b.jpg") });

		// Act
		var vm = harness.CreateViewModel().AddTo(disposables);

		// Assert
		vm.HasUnprocessedChanges.Value.ShouldBeTrue();
		vm.UnprocessedChangesCount.Value.ShouldBe(2);
		vm.SyncNotificationBadgeValue.Value.ShouldBe(2);
		vm.SyncNotificationLabel.Value.ShouldBe("NavMenu_SyncNotificationFormat");
	}

	/// <summary>
	/// 利用可能な更新情報が null → バージョンあり → バージョン空文字 → スキップ対象 → 別のバージョン に変化したときに、
	/// <see cref="NavigationMenuViewModel.HasAvailableUpdate"/> と
	/// <see cref="NavigationMenuViewModel.UpdateNotificationLabel"/> が正しく更新されることを検証します。
	/// </summary>
	[Fact]
	public void AvailableUpdate_WhenChangedOrSkipped_UpdatesNotificationProperties() {
		// Arrange
		using var disposables = new CompositeDisposable();
		var harness = new NavigationMenuTestHarness(disposables);
		var vm = harness.CreateViewModel().AddTo(disposables);

		vm.HasAvailableUpdate.Value.ShouldBeFalse();
		vm.UpdateNotificationLabel.Value.ShouldBe(string.Empty);

		// Act & Assert: バージョンあり
		harness.AvailableUpdate.Value = CreateUpdateInfo("1.2.3");
		vm.HasAvailableUpdate.Value.ShouldBeTrue();
		vm.UpdateNotificationLabel.Value.ShouldBe("NavMenu_UpdateAvailableFormat");

		// Act & Assert: バージョン空文字
		harness.AvailableUpdate.Value = CreateUpdateInfo(" ");
		vm.HasAvailableUpdate.Value.ShouldBeTrue();
		vm.UpdateNotificationLabel.Value.ShouldBe("NavMenu_UpdateAvailable");

		// Act & Assert: スキップ対象と一致
		harness.AvailableUpdate.Value = CreateUpdateInfo("1.2.3");
		harness.EnvironmentConfig.SkippedUpdateVersion.Value = "1.2.3";
		vm.HasAvailableUpdate.Value.ShouldBeFalse();
		vm.UpdateNotificationLabel.Value.ShouldBe(string.Empty);

		// Act & Assert: スキップ対象と異なるバージョンへ変化
		harness.AvailableUpdate.Value = CreateUpdateInfo("1.3.0");
		vm.HasAvailableUpdate.Value.ShouldBeTrue();
		vm.UpdateNotificationLabel.Value.ShouldBe("NavMenu_UpdateAvailableFormat");
	}

	private static AppUpdateInfo CreateUpdateInfo(string versionText) {
		return new AppUpdateInfo {
			TagName = string.IsNullOrWhiteSpace(versionText) ? string.Empty : $"v{versionText}",
			VersionText = versionText,
			CurrentVersionText = "1.0.0",
			ReleaseName = "Release",
			ReleaseNotes = string.Empty,
			HtmlUrl = "https://example.com/releases"
		};
	}

	private sealed class NavigationMenuTestHarness {
		private readonly StubStringProvider _stringProvider = new();

		public NavigationMenuTestHarness(CompositeDisposable disposables) {
			var dbFactoryMock = new Mock<IDbContextFactory<MediaDeckDbContext>>();
			this.Tracker = new FileChangeTracker(
				dbFactoryMock.Object,
				NullLogger<FileChangeTracker>.Instance,
				TestConfigModelFactory.Create()).AddTo(disposables);
			this.AvailableUpdate = new ReactiveProperty<AppUpdateInfo?>(null).AddTo(disposables);
			this.AppUpdateMock = new Mock<IAppUpdateService>();
			this.AppUpdateMock
				.SetupGet(x => x.AvailableUpdate)
				.Returns(this.AvailableUpdate);
		}

		public FileChangeTracker Tracker {
			get;
		}

		public ReactiveProperty<AppUpdateInfo?> AvailableUpdate {
			get;
		}

		public EnvironmentConfigModel EnvironmentConfig {
			get;
		} = new();

		public Mock<IAppUpdateService> AppUpdateMock {
			get;
		}

		public NavigationMenuViewModel CreateViewModel() {
			return new NavigationMenuViewModel(
				this.Tracker,
				this.AppUpdateMock.Object,
				this.EnvironmentConfig,
				this._stringProvider);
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