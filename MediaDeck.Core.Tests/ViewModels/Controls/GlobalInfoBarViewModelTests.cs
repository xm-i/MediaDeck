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

		using var first = new GlobalInfoBarViewModel(dispatcher, new WindowStateProvider(), new StubStringProvider());
		using var second = new GlobalInfoBarViewModel(dispatcher, new WindowStateProvider(), new StubStringProvider());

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
	public void ActionButton_ShowsLogWhenErrorNotificationIsShown() {
		var dispatcher = new AppNotificationDispatcher();
		dispatcher.Notify.OnNext(AppNotification.Error("保存に失敗しました", "エラー"));

		using var vm = new GlobalInfoBarViewModel(dispatcher, new WindowStateProvider(), new StubStringProvider());

		vm.Severity.Value.ShouldBe(NotificationSeverity.Error);
		vm.HasActionButton.Value.ShouldBeTrue();
		vm.IsSearchAgainAction.Value.ShouldBeFalse();
		vm.ActionButtonText.Value.ShouldBe("GlobalInfoBar_ShowLog");
		vm.ActionButtonToolTip.Value.ShouldBeNull();
	}

	/// <summary>
	/// 検索し直す操作が付いた通知では、重要度によらず検索し直すボタンが出て、次の通知では元に戻ることを検証します。
	/// </summary>
	[Theory]
	[InlineData(NotificationSeverity.Informational)]
	[InlineData(NotificationSeverity.Error)]
	public void ActionButton_ShowsSearchAgainWhenSpecified(NotificationSeverity severity) {
		using var context = new ManualSynchronizationContext();
		var dispatcher = new AppNotificationDispatcher();
		using var vm = new GlobalInfoBarViewModel(dispatcher, new WindowStateProvider(), new StubStringProvider());

		dispatcher.Notify.OnNext(CreateSearchAgain("検索し直してください") with {
			Severity = severity
		});
		dispatcher.Notify.OnNext(AppNotification.Info("操作なし", autoCloseMs: 0));
		context.RunAll();

		vm.HasActionButton.Value.ShouldBeTrue();
		vm.IsSearchAgainAction.Value.ShouldBeTrue();
		vm.ActionButtonText.Value.ShouldBe("GlobalInfoBar_SearchAgain");
		vm.ActionButtonToolTip.Value.ShouldBe("GlobalInfoBar_SearchAgain_ToolTip");

		CloseBar(vm);
		vm.Message.Value.ShouldBe("操作なし");
		vm.HasActionButton.Value.ShouldBeFalse();
		vm.IsSearchAgainAction.Value.ShouldBeFalse();
	}

	/// <summary>
	/// 検索し直すボタンを押すと、通知が閉じることを検証します。
	/// </summary>
	[Fact]
	public void SearchAgainCommand_ClosesNotification() {
		using var context = new ManualSynchronizationContext();
		var dispatcher = new AppNotificationDispatcher();
		using var vm = new GlobalInfoBarViewModel(dispatcher, new WindowStateProvider(), new StubStringProvider());
		dispatcher.Notify.OnNext(CreateSearchAgain("検索し直してください"));
		context.RunAll();

		vm.SearchAgainCommand.Execute(R3.Unit.Default);

		vm.IsOpen.Value.ShouldBeFalse();
	}

	/// <summary>
	/// 検索し直す同じ通知は、表示中と表示待ちの間は 1 件にまとめ、閉じたあとに届いたものは改めて表示することを検証します。
	/// </summary>
	[Fact]
	public void SearchAgainNotification_IsNotRepeatedWhileShownOrQueued() {
		using var context = new ManualSynchronizationContext();
		var dispatcher = new AppNotificationDispatcher();
		using var vm = new GlobalInfoBarViewModel(dispatcher, new WindowStateProvider(), new StubStringProvider());

		dispatcher.Notify.OnNext(CreateSearchAgain("反映しました"));
		dispatcher.Notify.OnNext(CreateSearchAgain("反映しました"));
		dispatcher.Notify.OnNext(CreateSearchAgain("別の内容"));
		dispatcher.Notify.OnNext(CreateSearchAgain("別の内容"));
		context.RunAll();
		vm.Message.Value.ShouldBe("反映しました");

		// ボタンを押したあと、閉じ終わる前に届いた分は、押したときの検索に間に合っていないおそれがあるため捨てない
		vm.SearchAgainCommand.Execute(R3.Unit.Default);
		dispatcher.Notify.OnNext(CreateSearchAgain("反映しました"));
		context.RunAll();

		CloseBar(vm);
		vm.Message.Value.ShouldBe("別の内容");
		CloseBar(vm);
		vm.Message.Value.ShouldBe("反映しました");
		vm.IsOpen.Value.ShouldBeTrue();
		CloseBar(vm);
		vm.IsOpen.Value.ShouldBeFalse();
	}

	/// <summary>
	/// 表示中に届いた通知が上書きせずに待たされ、閉じるたびに届いた順で表示されることを検証します。
	/// </summary>
	[Fact]
	public void Notifications_AreShownOneByOneInOrder() {
		using var context = new ManualSynchronizationContext();
		var dispatcher = new AppNotificationDispatcher();
		using var vm = new GlobalInfoBarViewModel(dispatcher, new WindowStateProvider(), new StubStringProvider());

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
		using var target = new GlobalInfoBarViewModel(dispatcher, new WindowStateProvider { State = targetState }, new StubStringProvider());
		using var other = new GlobalInfoBarViewModel(dispatcher, new WindowStateProvider { State = new WindowStateModel() }, new StubStringProvider());
		using var unassigned = new GlobalInfoBarViewModel(dispatcher, new WindowStateProvider(), new StubStringProvider());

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
		var vm = new GlobalInfoBarViewModel(dispatcher, new WindowStateProvider(), new StubStringProvider());
		vm.Dispose();

		Should.NotThrow(() => dispatcher.Notify.OnNext(AppNotification.Error("閉じたあと")));
		context.RunAll();

		vm.IsOpen.Value.ShouldBeFalse();
	}

	/// <summary>
	/// 検索し直す操作が付いた、自動では閉じない通知を作ります。
	/// </summary>
	/// <param name="message">通知メッセージ</param>
	/// <returns>作った通知</returns>
	private static AppNotification CreateSearchAgain(string message) {
		return AppNotification.Info(message, autoCloseMs: 0) with {
			Action = NotificationAction.SearchAgain
		};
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