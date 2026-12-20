using MediaDeck.Composition.Interfaces;
using MediaDeck.Composition.Objects;
using MediaDeck.Core.Models.NotificationDispatcher;

namespace MediaDeck.Core.Models.Files;

/// <summary>
/// 読み込めなかったファイル・登録に失敗したファイルを、一定時間ごとにまとめて画面へ通知します。
/// </summary>
[Inject(InjectServiceLifetime.Singleton, typeof(IFileReadProblemReporter))]
public class FileReadProblemReporter : IFileReadProblemReporter {
	/// <summary>
	/// 最初の報告から通知するまでの待ち時間の既定値。
	/// </summary>
	internal static readonly TimeSpan DefaultDelay = TimeSpan.FromSeconds(3);

	private readonly AppNotificationDispatcher _notificationDispatcher;
	private readonly IStringProvider _stringProvider;
	private readonly TimeSpan _delay;
	private readonly Lock _lock = new();
	private List<string> _unreadable = [];
	private List<string> _failed = [];
	private bool _isFlushScheduled;

	/// <summary>
	/// <see cref="FileReadProblemReporter"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="notificationDispatcher">通知ディスパッチャー。</param>
	/// <param name="stringProvider">文字列リソース。</param>
	public FileReadProblemReporter(AppNotificationDispatcher notificationDispatcher, IStringProvider stringProvider)
		: this(notificationDispatcher, stringProvider, DefaultDelay) {
	}

	/// <summary>
	/// 待ち時間を指定して <see cref="FileReadProblemReporter"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="notificationDispatcher">通知ディスパッチャー。</param>
	/// <param name="stringProvider">文字列リソース。</param>
	/// <param name="delay">最初の報告から通知するまでの待ち時間。</param>
	internal FileReadProblemReporter(AppNotificationDispatcher notificationDispatcher, IStringProvider stringProvider, TimeSpan delay) {
		this._notificationDispatcher = notificationDispatcher;
		this._stringProvider = stringProvider;
		this._delay = delay;
	}

	/// <inheritdoc />
	public void ReportUnreadable(string filePath) {
		this.Add(filePath, false);
	}

	/// <inheritdoc />
	public void ReportRegistrationFailed(string filePath) {
		this.Add(filePath, true);
	}

	/// <summary>
	/// 溜まっている報告をまとめて通知します。
	/// </summary>
	internal void Flush() {
		List<string> unreadable;
		List<string> failed;
		lock (this._lock) {
			unreadable = this._unreadable;
			failed = this._failed;
			this._unreadable = [];
			this._failed = [];
			this._isFlushScheduled = false;
		}

		if (unreadable.Count > 0) {
			this._notificationDispatcher.Notify.OnNext(AppNotification.Warning(
				this.CreateMessage(unreadable, "FileReadProblem_Unreadable_Single", "FileReadProblem_Unreadable_Multiple"),
				this._stringProvider.GetString("FileReadProblem_Unreadable_Title"),
				0));
		}
		if (failed.Count > 0) {
			this._notificationDispatcher.Notify.OnNext(AppNotification.Error(
				this.CreateMessage(failed, "FileReadProblem_RegistrationFailed_Single", "FileReadProblem_RegistrationFailed_Multiple"),
				this._stringProvider.GetString("FileReadProblem_RegistrationFailed_Title")));
		}
	}

	/// <summary>
	/// 報告を溜め、まだ通知が予約されていなければ予約します。
	/// </summary>
	/// <param name="filePath">対象ファイルのフルパス。</param>
	/// <param name="isFailed">登録に失敗した報告なら true。</param>
	private void Add(string filePath, bool isFailed) {
		lock (this._lock) {
			var list = isFailed ? this._failed : this._unreadable;
			if (!list.Contains(filePath, StringComparer.OrdinalIgnoreCase)) {
				list.Add(filePath);
			}
			if (this._isFlushScheduled) {
				return;
			}
			this._isFlushScheduled = true;
		}
		_ = this.FlushLaterAsync();
	}

	/// <summary>
	/// 待ち時間の後に通知します。
	/// </summary>
	/// <returns>非同期操作を表すタスク。</returns>
	private async Task FlushLaterAsync() {
		await Task.Delay(this._delay, CancellationToken.None).ConfigureAwait(false);
		this.Flush();
	}

	/// <summary>
	/// 件数に応じた通知メッセージを作ります。
	/// </summary>
	/// <param name="paths">対象ファイルのフルパス一覧。</param>
	/// <param name="singleKey">1 件のときのリソースキー。</param>
	/// <param name="multipleKey">複数件のときのリソースキー。</param>
	/// <returns>通知メッセージ。</returns>
	private string CreateMessage(List<string> paths, string singleKey, string multipleKey) {
		var firstName = Path.GetFileName(paths[0]);
		return paths.Count == 1
			? this._stringProvider.GetString(singleKey, firstName)
			: this._stringProvider.GetPluralString(multipleKey, paths.Count, paths.Count, firstName);
	}
}