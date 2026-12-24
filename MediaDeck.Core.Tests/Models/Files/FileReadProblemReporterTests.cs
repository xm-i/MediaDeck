using MediaDeck.Composition.Interfaces;
using MediaDeck.Composition.Objects;
using MediaDeck.Core.Models.Files;
using MediaDeck.Core.Models.NotificationDispatcher;

using Moq;

using R3;

using Shouldly;

namespace MediaDeck.Core.Tests.Models.Files;

/// <summary>
/// <see cref="FileReadProblemReporter"/> のテスト。
/// </summary>
public sealed class FileReadProblemReporterTests : IDisposable {
	private readonly AppNotificationDispatcher _dispatcher = new();
	private readonly List<AppNotification> _notifications = [];
	private readonly IDisposable _subscription;
	private readonly FileReadProblemReporter _sut;

	public FileReadProblemReporterTests() {
		this._subscription = this._dispatcher.Notify.Subscribe(x => this._notifications.Add(x));
		// 自動の通知は待たず、テストから Flush を呼んで確認する
		this._sut = new FileReadProblemReporter(this._dispatcher, CreateStringProvider(), TimeSpan.FromHours(1));
	}

	public void Dispose() {
		this._subscription.Dispose();
	}

	/// <summary>
	/// 報告がなければ何も通知しないことを確認します。
	/// </summary>
	[Fact]
	public void Flush_NoReports_DoesNotNotify() {
		this._sut.Flush();

		this._notifications.ShouldBeEmpty();
	}

	/// <summary>
	/// 読み込めなかったファイルが 1 件なら、ファイル名入りの警告を閉じるまで表示することを確認します。
	/// </summary>
	[Fact]
	public void Flush_SingleUnreadable_NotifiesWarningWithFileName() {
		this._sut.ReportUnreadable(Path.Combine("dir", "book.rar"));

		this._sut.Flush();

		var notification = this._notifications.ShouldHaveSingleItem();
		notification.Severity.ShouldBe(NotificationSeverity.Warning);
		notification.AutoCloseMilliseconds.ShouldBe(0);
		notification.Title.ShouldBe("FileReadProblem_Unreadable_Title");
		notification.Message.ShouldBe("FileReadProblem_Unreadable_Single:book.rar");
	}

	/// <summary>
	/// 複数件はまとめて 1 件の通知にし、同じパスの重複は数えないことを確認します。
	/// </summary>
	[Fact]
	public void Flush_MultipleUnreadable_NotifiesOnceWithDistinctCount() {
		this._sut.ReportUnreadable(Path.Combine("dir", "a.rar"));
		this._sut.ReportUnreadable(Path.Combine("dir", "b.7z"));
		this._sut.ReportUnreadable(Path.Combine("DIR", "A.RAR"));

		this._sut.Flush();

		var notification = this._notifications.ShouldHaveSingleItem();
		notification.Message.ShouldBe("FileReadProblem_Unreadable_Multiple:2,a.rar");
	}

	/// <summary>
	/// 登録の失敗はエラーとして、読み込めなかったファイルとは別に通知することを確認します。
	/// </summary>
	[Fact]
	public void Flush_FailedAndUnreadable_NotifiesSeparately() {
		this._sut.ReportUnreadable("a.rar");
		this._sut.ReportRegistrationFailed("c.png");

		this._sut.Flush();

		this._notifications.Count.ShouldBe(2);
		this._notifications[0].Severity.ShouldBe(NotificationSeverity.Warning);
		var failed = this._notifications[1];
		failed.Severity.ShouldBe(NotificationSeverity.Error);
		failed.Title.ShouldBe("FileReadProblem_RegistrationFailed_Title");
		failed.Message.ShouldBe("FileReadProblem_RegistrationFailed_Single:c.png");
	}

	/// <summary>
	/// 通知した報告は消え、続けて Flush しても再通知しないことを確認します。
	/// </summary>
	[Fact]
	public void Flush_Twice_NotifiesOnlyOnce() {
		this._sut.ReportRegistrationFailed("c.png");

		this._sut.Flush();
		this._sut.Flush();

		this._notifications.ShouldHaveSingleItem();
	}

	/// <summary>
	/// 報告から待ち時間が過ぎると、自動で通知することを確認します。
	/// </summary>
	[Fact]
	public async Task Report_AfterDelay_NotifiesAutomatically() {
		using var notified = new SemaphoreSlim(0);
		using var subscription = this._dispatcher.Notify.Subscribe(_ => notified.Release());
		var sut = new FileReadProblemReporter(this._dispatcher, CreateStringProvider(), TimeSpan.FromMilliseconds(10));

		sut.ReportUnreadable("a.rar");

		(await notified.WaitAsync(TimeSpan.FromSeconds(5))).ShouldBeTrue();
	}

	/// <summary>
	/// キーと引数をそのまま並べた文字列を返す文字列リソースのモックを作ります。
	/// </summary>
	/// <returns>文字列リソース。</returns>
	private static IStringProvider CreateStringProvider() {
		var stringProvider = new Mock<IStringProvider>();
		stringProvider.Setup(x => x.GetString(It.IsAny<string>())).Returns<string>(key => key);
		stringProvider
			.Setup(x => x.GetString(It.IsAny<string>(), It.IsAny<object?[]>()))
			.Returns<string, object?[]>((key, args) => $"{key}:{string.Join(",", args)}");
		stringProvider
			.Setup(x => x.GetPluralString(It.IsAny<string>(), It.IsAny<long>(), It.IsAny<object?[]>()))
			.Returns<string, long, object?[]>((key, count, args) => {
				var effectiveArgs = args is { Length: > 0 } ? args : [count];
				return $"{key}:{string.Join(",", effectiveArgs)}";
			});
		return stringProvider.Object;
	}
}