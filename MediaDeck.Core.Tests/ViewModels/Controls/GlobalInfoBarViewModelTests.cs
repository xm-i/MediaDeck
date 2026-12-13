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
}