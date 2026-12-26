using MediaDeck.Common.Base;
using MediaDeck.Composition.Database;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces.MediaItemTypes.Models;
using MediaDeck.Composition.Stores.Config.Model;
using MediaDeck.Composition.Tables;
using MediaDeck.Core.Models.NotificationDispatcher;
using Microsoft.Extensions.Logging;

namespace MediaDeck.Core.Services.ViewHistory;

/// <summary>
/// ファイルを開いた履歴（<see cref="MediaItemViewHistory"/>）と、最終閲覧日時（<see cref="MediaItem.LastViewedTime"/>）をデータベースに記録するサービス。
/// </summary>
[Inject(InjectServiceLifetime.Singleton, typeof(IMediaViewHistoryService))]
public class MediaViewHistoryService : ServiceBase, IMediaViewHistoryService {
	private readonly IDbContextFactory<MediaDeckDbContext> _dbFactory;
	private readonly IDatabaseWriteCoordinator _databaseWriteCoordinator;
	private readonly UiConfigModel _uiConfig;
	private readonly ILogger<MediaViewHistoryService> _logger;
	private readonly TimeProvider _timeProvider;
	private readonly Lock _lock = new();
	private Task _lastTask = Task.CompletedTask;

	/// <summary>
	/// <see cref="MediaViewHistoryService"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="dbFactory">データベースコンテキストファクトリー。</param>
	/// <param name="databaseWriteCoordinator">データベース書き込み直列化サービス。</param>
	/// <param name="uiConfig">UI 設定。</param>
	/// <param name="logger">ロガー。</param>
	/// <param name="timeProvider">開いた日時を求めるための時計。省略した場合はシステムの時計。</param>
	public MediaViewHistoryService(
		IDbContextFactory<MediaDeckDbContext> dbFactory,
		IDatabaseWriteCoordinator databaseWriteCoordinator,
		UiConfigModel uiConfig,
		ILogger<MediaViewHistoryService> logger,
		TimeProvider? timeProvider = null) {
		this._dbFactory = dbFactory;
		this._databaseWriteCoordinator = databaseWriteCoordinator;
		this._uiConfig = uiConfig;
		this._logger = logger;
		this._timeProvider = timeProvider ?? TimeProvider.System;
	}

	/// <inheritdoc />
	public void Record(IMediaItemModel file, MediaViewSource source) {
		ArgumentNullException.ThrowIfNull(file);
		if (this.RecordCore(file.Id, source) is not { } viewedTime) {
			return;
		}
		file.LastViewedTime = viewedTime;
		file.NotifyChanged();
	}

	/// <inheritdoc />
	public void Record(long mediaItemId, MediaViewSource source) {
		this.RecordCore(mediaItemId, source);
	}

	/// <inheritdoc />
	public Task ClearAsync() {
		return this.Enqueue(async () => {
			await this._databaseWriteCoordinator.ExecuteAsync(this.DeleteAllAsync).ConfigureAwait(false);
			FileNotifications.ViewHistoryCleared.OnNext(Unit.Default);
		});
	}

	/// <inheritdoc />
	public Task FlushAsync() {
		lock (this._lock) {
			return WaitIgnoringErrorsAsync(this._lastTask);
		}
	}

	/// <summary>
	/// 設定でオンの場合に、開いたことの保存を予約します。
	/// </summary>
	/// <param name="mediaItemId">メディアアイテム ID。</param>
	/// <param name="source">どこで開いたか。</param>
	/// <returns>記録する日時。記録しない場合は <c>null</c>。</returns>
	private DateTime? RecordCore(long mediaItemId, MediaViewSource source) {
		if (!this._uiConfig.RecordViewHistory.Value) {
			return null;
		}
		var viewedTime = this._timeProvider.GetLocalNow().DateTime;
		_ = this.Enqueue(() => this.SaveAsync(mediaItemId, viewedTime, source));
		return viewedTime;
	}

	/// <summary>
	/// 処理を、前の処理のあとに続けて行うよう予約します。開いた順に保存し、消去より前に開いた記録が消去のあとに残らないようにするためです。
	/// SQLite への書き込みは呼び出したスレッドで行われるため、UI スレッドを止めないようスレッドプールで実行します。
	/// </summary>
	/// <param name="action">処理。</param>
	/// <returns>処理を表すタスク。</returns>
	private Task Enqueue(Func<Task> action) {
		lock (this._lock) {
			var previous = this._lastTask;
			var task = Task.Run(async () => {
				await WaitIgnoringErrorsAsync(previous).ConfigureAwait(false);
				await action().ConfigureAwait(false);
			});
			this._lastTask = task;
			return task;
		}
	}

	/// <summary>
	/// 履歴を保存します。失敗しても閲覧には影響しないため、例外は記録だけします。
	/// </summary>
	/// <param name="mediaItemId">メディアアイテム ID。</param>
	/// <param name="viewedTime">開いた日時。</param>
	/// <param name="source">どこで開いたか。</param>
	/// <returns>保存を表すタスク。</returns>
	private async Task SaveAsync(long mediaItemId, DateTime viewedTime, MediaViewSource source) {
		try {
			await this._databaseWriteCoordinator.ExecuteAsync(ct => this.InsertAsync(mediaItemId, viewedTime, source, ct)).ConfigureAwait(false);
			FileNotifications.ViewHistoryRecorded.OnNext(Unit.Default);
		} catch (OperationCanceledException) {
			// アプリの終了処理が始まったあとの書き込みは受け付けられないため、保存せずに終える
		} catch (Exception ex) {
			this._logger.LogError(ex, "閲覧履歴の保存に失敗しました。MediaItemId={MediaItemId}", mediaItemId);
		}
	}

	/// <summary>
	/// 最終閲覧日時を書き換えて、履歴を 1 件加えます。登録を削除されたファイルの場合は何もしません。
	/// </summary>
	/// <param name="mediaItemId">メディアアイテム ID。</param>
	/// <param name="viewedTime">開いた日時。</param>
	/// <param name="source">どこで開いたか。</param>
	/// <param name="cancellationToken">キャンセルトークン。</param>
	/// <returns>書き込みを表すタスク。</returns>
	private async Task InsertAsync(long mediaItemId, DateTime viewedTime, MediaViewSource source, CancellationToken cancellationToken) {
		await using var db = await this._dbFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
		await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);
		var updated = await db.MediaItems
			.Where(x => x.MediaItemId == mediaItemId)
			.ExecuteUpdateAsync(s => s.SetProperty(x => x.LastViewedTime, viewedTime), cancellationToken)
			.ConfigureAwait(false);
		if (updated == 0) {
			return;
		}
		db.MediaItemViewHistories.Add(new MediaItemViewHistory {
			MediaItemId = mediaItemId,
			ViewedTime = viewedTime,
			ViewSource = source
		});
		await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
		await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
	}

	/// <summary>
	/// すべての履歴を削除し、最終閲覧日時を空にします。
	/// </summary>
	/// <param name="cancellationToken">キャンセルトークン。</param>
	/// <returns>書き込みを表すタスク。</returns>
	private async Task DeleteAllAsync(CancellationToken cancellationToken) {
		await using var db = await this._dbFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
		await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);
		await db.MediaItemViewHistories.ExecuteDeleteAsync(cancellationToken).ConfigureAwait(false);
		await db.MediaItems
			.Where(x => x.LastViewedTime != null)
			.ExecuteUpdateAsync(s => s.SetProperty(x => x.LastViewedTime, (DateTime?)null), cancellationToken)
			.ConfigureAwait(false);
		await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
	}

	/// <summary>
	/// 処理が終わるのを待ちます。失敗は、予約した側で扱うためここでは無視します。
	/// </summary>
	/// <param name="task">処理を表すタスク。</param>
	private static async Task WaitIgnoringErrorsAsync(Task task) {
		await task.ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
	}
}