using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using MediaDeck.Common.Base;
using MediaDeck.Composition.Database;
using MediaDeck.Composition.Interfaces.MediaItemTypes.Models;
using MediaDeck.Composition.Stores.Config.Model;
using MediaDeck.Composition.Tables;
using MediaDeck.MediaItemTypes.Video.Utils;
using Microsoft.Extensions.Logging;

namespace MediaDeck.MediaItemTypes.Video.Services;

/// <summary>
/// 動画の再生をやめた位置をメモリー上とデータベース（<see cref="VideoFile.ResumeTime"/>）に覚えるサービス。
/// </summary>
/// <remarks>
/// 同じ動画を別のタブや全画面表示で開いても最新の位置から始められるよう、起動してから再生した動画の位置はこのサービスが持つ。
/// </remarks>
[Inject(InjectServiceLifetime.Singleton, typeof(IVideoResumePositionService))]
public class VideoResumePositionService : ServiceBase, IVideoResumePositionService {
	/// <summary>
	/// 再生を続けている間に、位置をデータベースへ保存する間隔。アプリが異常終了したときに失う位置を短くするために保存します。
	/// </summary>
	public static readonly TimeSpan SaveInterval = TimeSpan.FromSeconds(30);

	/// <summary>
	/// 起動してから再生した動画 1 件の位置。
	/// </summary>
	private sealed class Entry {
		/// <summary>
		/// 最新の位置（秒）。最初から再生する場合は <c>null</c>。
		/// </summary>
		public double? Seconds {
			get;
			set;
		}

		/// <summary>
		/// まだデータベースへ保存していない変更があるかどうか。
		/// </summary>
		public bool IsDirty {
			get;
			set;
		}

		/// <summary>
		/// 最後に保存を始めた日時。まだ保存していない場合は、最初に位置を受け取った日時。
		/// </summary>
		public DateTimeOffset LastSavedAt {
			get;
			set;
		}
	}

	private readonly IDbContextFactory<MediaDeckDbContext> _dbFactory;
	private readonly IDatabaseWriteCoordinator _databaseWriteCoordinator;
	private readonly UiConfigModel _uiConfig;
	private readonly ILogger<VideoResumePositionService> _logger;
	private readonly TimeProvider _timeProvider;
	private readonly Lock _lock = new();
	private readonly Dictionary<long, Entry> _entries = [];
	private Task _saveTask = Task.CompletedTask;

	/// <summary>
	/// <see cref="VideoResumePositionService"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="dbFactory">データベースコンテキストファクトリー。</param>
	/// <param name="databaseWriteCoordinator">データベース書き込み直列化サービス。</param>
	/// <param name="uiConfig">UI 設定。</param>
	/// <param name="logger">ロガー。</param>
	public VideoResumePositionService(
		IDbContextFactory<MediaDeckDbContext> dbFactory,
		IDatabaseWriteCoordinator databaseWriteCoordinator,
		UiConfigModel uiConfig,
		ILogger<VideoResumePositionService> logger)
		: this(dbFactory, databaseWriteCoordinator, uiConfig, logger, TimeProvider.System) {
	}

	/// <summary>
	/// テスト用に時刻の取得元を指定して <see cref="VideoResumePositionService"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="dbFactory">データベースコンテキストファクトリー。</param>
	/// <param name="databaseWriteCoordinator">データベース書き込み直列化サービス。</param>
	/// <param name="uiConfig">UI 設定。</param>
	/// <param name="logger">ロガー。</param>
	/// <param name="timeProvider">時刻の取得元。</param>
	internal VideoResumePositionService(
		IDbContextFactory<MediaDeckDbContext> dbFactory,
		IDatabaseWriteCoordinator databaseWriteCoordinator,
		UiConfigModel uiConfig,
		ILogger<VideoResumePositionService> logger,
		TimeProvider timeProvider) {
		this._dbFactory = dbFactory;
		this._databaseWriteCoordinator = databaseWriteCoordinator;
		this._uiConfig = uiConfig;
		this._logger = logger;
		this._timeProvider = timeProvider;
	}

	/// <inheritdoc />
	public TimeSpan? GetResumePosition(IMediaItemModel file) {
		ArgumentNullException.ThrowIfNull(file);
		return this.GetResumePosition(file.Id, file.ResumeTime, file.Duration);
	}

	/// <inheritdoc />
	public TimeSpan? GetResumePosition(long mediaItemId, double? storedSeconds, double? durationSeconds) {
		if (!this._uiConfig.ResumeVideoPlayback.Value) {
			return null;
		}
		double? seconds;
		lock (this._lock) {
			seconds = this._entries.TryGetValue(mediaItemId, out var entry) ? entry.Seconds : storedSeconds;
		}
		return VideoResumePolicy.GetResumePosition(seconds, durationSeconds);
	}

	/// <inheritdoc />
	public void Report(IMediaItemModel file, TimeSpan position, TimeSpan duration, bool isSuspended) {
		ArgumentNullException.ThrowIfNull(file);
		this.Report(file.Id, file.ResumeTime, position, duration, isSuspended);
	}

	/// <inheritdoc />
	public void Report(long mediaItemId, double? storedSeconds, TimeSpan position, TimeSpan duration, bool isSuspended) {
		if (!this._uiConfig.ResumeVideoPlayback.Value) {
			return;
		}
		var seconds = VideoResumePolicy.GetPositionToStore(position, duration);
		var now = this._timeProvider.GetUtcNow();
		lock (this._lock) {
			if (!this._entries.TryGetValue(mediaItemId, out var entry)) {
				entry = new Entry {
					Seconds = storedSeconds,
					LastSavedAt = now
				};
				this._entries.Add(mediaItemId, entry);
			}
			if (!Nullable.Equals(entry.Seconds, seconds)) {
				entry.Seconds = seconds;
				entry.IsDirty = true;
			}
			if (entry.IsDirty && (isSuspended || now - entry.LastSavedAt >= SaveInterval)) {
				this.EnqueueSave(mediaItemId, entry, now);
			}
		}
	}

	/// <inheritdoc />
	public Task FlushAsync() {
		var now = this._timeProvider.GetUtcNow();
		lock (this._lock) {
			foreach (var (mediaItemId, entry) in this._entries) {
				if (entry.IsDirty) {
					this.EnqueueSave(mediaItemId, entry, now);
				}
			}
			return this._saveTask;
		}
	}

	/// <summary>
	/// 保存を、進行中の保存のあとに続けて行うよう予約します。<see cref="_lock"/> を取得した状態で呼び出します。
	/// SQLite への書き込みは呼び出したスレッドで行われるため、UI スレッドを止めないようスレッドプールで実行します。
	/// </summary>
	/// <param name="mediaItemId">メディアアイテム ID。</param>
	/// <param name="entry">保存する位置。</param>
	/// <param name="now">今の日時。</param>
	private void EnqueueSave(long mediaItemId, Entry entry, DateTimeOffset now) {
		entry.IsDirty = false;
		entry.LastSavedAt = now;
		var previous = this._saveTask;
		var seconds = entry.Seconds;
		this._saveTask = Task.Run(async () => {
			await previous.ConfigureAwait(false);
			await this.SaveAsync(mediaItemId, seconds).ConfigureAwait(false);
		});
	}

	/// <summary>
	/// 位置をデータベースへ保存します。失敗しても再生には影響しないため、例外は記録だけして、次の区切りで保存し直せるようにします。
	/// </summary>
	/// <param name="mediaItemId">メディアアイテム ID。</param>
	/// <param name="seconds">保存する位置（秒）。</param>
	/// <returns>保存を表すタスク。</returns>
	private async Task SaveAsync(long mediaItemId, double? seconds) {
		try {
			await this._databaseWriteCoordinator.ExecuteAsync(ct => this.UpdateResumeTimeAsync(mediaItemId, seconds, ct)).ConfigureAwait(false);
		} catch (OperationCanceledException) {
			// アプリの終了処理が始まったあとの書き込みは受け付けられないため、保存せずに終える
		} catch (Exception ex) {
			this._logger.LogError(ex, "動画の再生をやめた位置の保存に失敗しました。MediaItemId={MediaItemId}", mediaItemId);
			lock (this._lock) {
				if (this._entries.TryGetValue(mediaItemId, out var entry)) {
					entry.IsDirty = true;
				}
			}
		}
	}

	/// <summary>
	/// 動画情報の行の <see cref="VideoFile.ResumeTime"/> だけを書き換えます。行がない場合は、覚える位置があるときだけ行を作ります。
	/// </summary>
	/// <param name="mediaItemId">メディアアイテム ID。</param>
	/// <param name="seconds">保存する位置（秒）。</param>
	/// <param name="cancellationToken">キャンセルトークン。</param>
	/// <returns>書き込みを表すタスク。</returns>
	private async Task UpdateResumeTimeAsync(long mediaItemId, double? seconds, CancellationToken cancellationToken) {
		await using var db = await this._dbFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
		var updated = await db.VideoFiles
			.Where(x => x.MediaItemId == mediaItemId)
			.ExecuteUpdateAsync(s => s.SetProperty(x => x.ResumeTime, seconds), cancellationToken)
			.ConfigureAwait(false);
		if (updated > 0 || seconds is null) {
			return;
		}
		// 再生中に登録を削除された動画には、行を作らない
		if (!await db.MediaItems.AnyAsync(x => x.MediaItemId == mediaItemId, cancellationToken).ConfigureAwait(false)) {
			return;
		}
		db.VideoFiles.Add(new VideoFile {
			MediaItemId = mediaItemId,
			ResumeTime = seconds
		});
		await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
	}
}