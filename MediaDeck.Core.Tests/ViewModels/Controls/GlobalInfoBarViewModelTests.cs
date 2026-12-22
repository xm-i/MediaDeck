using MediaDeck.Composition.Objects;
using MediaDeck.Composition.Stores.State.Model;
using MediaDeck.Core.Models.NotificationDispatcher;
using MediaDeck.ViewModels.Controls;
using Shouldly;

namespace MediaDeck.Core.Tests.ViewModels.Controls;

/// <summary>
/// <see cref="GlobalInfoBarViewModel"/> の単体テスト。
/// </summary>
public sealed class GlobalInfoBarViewModelTests {
	/// <summary>
	/// ウィンドウ（ViewModel）ができる前に発行された通知が、最初に作られた ViewModel で表示されることを検証します。
	/// 設定ファイルの破損通知はアプリ起動直後、ウィンドウより先に発行されるためです。
	/// </summary>
	[Fact]
	public void Constructor_ShowsNotificationPublishedBeforeWindowWasCreated() {
		var dispatcher = new AppNotificationDispatcher();
		dispatcher.Notify.OnNext(AppNotification.Error("設定ファイルが破損しています", "設定読み込みエラー"));

		using var first = new GlobalInfoBarViewModel(dispatcher, new WindowStateProvider());
		using var second = new GlobalInfoBarViewModel(dispatcher, new WindowStateProvider());

		first.IsOpen.Value.ShouldBeTrue();
		first.Message.Value.ShouldBe("設定ファイルが破損しています");
		first.Title.Value.ShouldBe("設定読み込みエラー");
		first.Severity.Value.ShouldBe(NotificationSeverity.Error);

		// 同じ通知が 2 つ目のウィンドウで重複表示されないこと
		second.IsOpen.Value.ShouldBeFalse();
	}

	/// <summary>
	/// ログを表示するボタンが、警告とエラーの通知のときだけ出ることを検証します。
	/// </summary>
	[Theory]
	[InlineData(NotificationSeverity.Informational, false)]
	[InlineData(NotificationSeverity.Success, false)]
	[InlineData(NotificationSeverity.Warning, true)]
	[InlineData(NotificationSeverity.Error, true)]
	public void IsLogRelevant_IsTrueOnlyForWarningAndError(NotificationSeverity severity, bool expected) {
		GlobalInfoBarViewModel.IsLogRelevant(severity).ShouldBe(expected);
	}

	/// <summary>
	/// エラーの通知を表示すると、ログを表示するボタンが出ることを検証します。
	/// </summary>
	[Fact]
	public void CanShowLog_IsTrueWhenErrorNotificationIsShown() {
		var dispatcher = new AppNotificationDispatcher();
		dispatcher.Notify.OnNext(AppNotification.Error("保存に失敗しました", "エラー"));

		using var vm = new GlobalInfoBarViewModel(dispatcher, new WindowStateProvider());

		vm.Severity.Value.ShouldBe(NotificationSeverity.Error);
		vm.CanShowLog.Value.ShouldBeTrue();
	}

	/// <summary>
	/// 表示中に届いた通知が上書きせずに待たされ、閉じるたびに届いた順で表示されることを検証します。
	/// </summary>
	[Fact]
	public void Notifications_AreShownOneByOneInOrder() {
		using var context = new ManualSynchronizationContext();
		var dispatcher = new AppNotificationDispatcher();
		using var vm = new GlobalInfoBarViewModel(dispatcher, new WindowStateProvider());

		dispatcher.Notify.OnNext(AppNotification.Error("1 件目"));
		dispatcher.Notify.OnNext(AppNotification.Error("2 件目"));
		dispatcher.Notify.OnNext(AppNotification.Warning("3 件目", autoCloseMs: 0));
		context.RunAll();
		vm.Message.Value.ShouldBe("1 件目");

		CloseBar(vm);
		vm.Message.Value.ShouldBe("2 件目");
		vm.IsOpen.Value.ShouldBeTrue();

		CloseBar(vm);
		vm.Message.Value.ShouldBe("3 件目");
		vm.Severity.Value.ShouldBe(NotificationSeverity.Warning);

		CloseBar(vm);
		vm.IsOpen.Value.ShouldBeFalse();
	}

	/// <summary>
	/// 宛先のウィンドウが指定された通知が、そのウィンドウにだけ表示されることを検証します。
	/// </summary>
	[Fact]
	public void TargetedNotification_IsShownOnlyInTargetWindow() {
		using var context = new ManualSynchronizationContext();
		var dispatcher = new AppNotificationDispatcher();
		var targetState = new WindowStateModel();
		using var target = new GlobalInfoBarViewModel(dispatcher, new WindowStateProvider { State = targetState });
		using var other = new GlobalInfoBarViewModel(dispatcher, new WindowStateProvider { State = new WindowStateModel() });
		using var unassigned = new GlobalInfoBarViewModel(dispatcher, new WindowStateProvider());

		dispatcher.Notify.OnNext(AppNotification.Error("宛先あり") with {
			TargetWindowId = targetState.WindowId
		});
		context.RunAll();

		target.IsOpen.Value.ShouldBeTrue();
		other.IsOpen.Value.ShouldBeFalse();
		unassigned.IsOpen.Value.ShouldBeFalse();
	}

	/// <summary>
	/// ウィンドウを閉じたあとに届いた通知で、破棄済みの表示が開かないことを検証します。
	/// </summary>
	[Fact]
	public void AfterDispose_IgnoresNotifications() {
		using var context = new ManualSynchronizationContext();
		var dispatcher = new AppNotificationDispatcher();
		var vm = new GlobalInfoBarViewModel(dispatcher, new WindowStateProvider());
		vm.Dispose();

		Should.NotThrow(() => dispatcher.Notify.OnNext(AppNotification.Error("閉じたあと")));
		context.RunAll();

		vm.IsOpen.Value.ShouldBeFalse();
	}

	/// <summary>
	/// 利用者が通知を閉じたときの View の動きを再現します。
	/// </summary>
	/// <param name="vm">対象の ViewModel</param>
	private static void CloseBar(GlobalInfoBarViewModel vm) {
		vm.IsOpen.Value = false;
		vm.ClosedCommand.Execute(R3.Unit.Default);
	}
}