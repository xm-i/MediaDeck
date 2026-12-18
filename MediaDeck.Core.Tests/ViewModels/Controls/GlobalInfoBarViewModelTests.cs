using MediaDeck.Composition.Objects;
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
}