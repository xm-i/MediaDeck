using MediaDeck.Composition.Objects;
using MediaDeck.Core.Models.NotificationDispatcher;
using R3;
using Shouldly;

namespace MediaDeck.Core.Tests.Models.NotificationDispatcher;

/// <summary>
/// <see cref="AppNotificationDispatcher"/> のテストクラス
/// </summary>
public class AppNotificationDispatcherTests {
	/// <summary>
	/// 通知が正しく発行され、購読者が受信できることを検証します。
	/// </summary>
	[Fact]
	public void Notify_EmitsNotificationToSubscriber() {
		// Arrange
		var dispatcher = new AppNotificationDispatcher();
		AppNotification? receivedNotification = null;
		using var disposable = dispatcher.Notify.Subscribe(n => receivedNotification = n);
		var notification = AppNotification.Info("Test Message", "Test Title");

		// Act
		dispatcher.Notify.OnNext(notification);

		// Assert
		receivedNotification.ShouldNotBeNull();
		receivedNotification.Message.ShouldBe("Test Message");
		receivedNotification.Title.ShouldBe("Test Title");
		receivedNotification.Severity.ShouldBe(NotificationSeverity.Informational);
	}

	/// <summary>
	/// 複数の購読者が同じ通知を受信できることを検証します。
	/// </summary>
	[Fact]
	public void Notify_EmitsNotificationToMultipleSubscribers() {
		// Arrange
		var dispatcher = new AppNotificationDispatcher();
		var receivedCount = 0;
		using var disposable1 = dispatcher.Notify.Subscribe(_ => receivedCount++);
		using var disposable2 = dispatcher.Notify.Subscribe(_ => receivedCount++);
		var notification = AppNotification.Success("Success Message");

		// Act
		dispatcher.Notify.OnNext(notification);

		// Assert
		receivedCount.ShouldBe(2);
	}

	/// <summary>
	/// 購読解除後は通知を受信しないことを検証します。
	/// </summary>
	[Fact]
	public void Notify_DoesNotEmitToUnsubscribedObserver() {
		// Arrange
		var dispatcher = new AppNotificationDispatcher();
		var receivedCount = 0;
		var disposable = dispatcher.Notify.Subscribe(_ => receivedCount++);
		var notification = AppNotification.Warning("Warning Message");

		// Act
		dispatcher.Notify.OnNext(notification);
		disposable.Dispose();
		dispatcher.Notify.OnNext(notification);

		// Assert
		receivedCount.ShouldBe(1);
	}

	/// <summary>
	/// 購読者がいない間に発行された通知が保留され、最初の取り出しで発行順に返り、2 回目以降は空になることを検証します。
	/// </summary>
	[Fact]
	public void TakePendingNotifications_ReturnsNotificationsPublishedBeforeTakeOnlyOnce() {
		var dispatcher = new AppNotificationDispatcher();
		var first = AppNotification.Error("Config corrupted");
		var second = AppNotification.Error("State corrupted");

		dispatcher.Notify.OnNext(first);
		dispatcher.Notify.OnNext(second);

		var pending = dispatcher.TakePendingNotifications();
		pending.Count.ShouldBe(2);
		pending[0].ShouldBeSameAs(first);
		pending[1].ShouldBeSameAs(second);

		dispatcher.Notify.OnNext(AppNotification.Info("After take"));
		dispatcher.TakePendingNotifications().ShouldBeEmpty();
	}

	/// <summary>
	/// 保留される通知が上限件数で打ち切られることを検証します。
	/// </summary>
	[Fact]
	public void TakePendingNotifications_LimitsNumberOfPendingNotifications() {
		var dispatcher = new AppNotificationDispatcher();

		for (var i = 0; i < AppNotificationDispatcher.MaxPendingNotifications + 10; i++) {
			dispatcher.Notify.OnNext(AppNotification.Info($"Message {i}"));
		}

		dispatcher.TakePendingNotifications().Count.ShouldBe(AppNotificationDispatcher.MaxPendingNotifications);
	}
}