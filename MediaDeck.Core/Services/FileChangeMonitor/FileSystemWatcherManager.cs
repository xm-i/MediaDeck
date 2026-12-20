using System.Collections.Concurrent;

using Microsoft.Extensions.Logging;

namespace MediaDeck.Core.Services.FileChangeMonitor;

/// <summary>
/// FileSystemWatcherの生成・破棄・イベント登録を一元管理するクラスです。
/// </summary>
/// <remarks>
/// 監視を開始できなかったフォルダー（ドライブ未接続など）と、エラーで停止した監視は「再試行待ち」として保持し、
/// <see cref="RetryInterval"/> ごとに監視の再開を試みます。
/// </remarks>
public sealed class FileSystemWatcherManager : IDisposable {
	/// <summary>
	/// 停止した監視の再開を試みる間隔
	/// </summary>
	public static readonly TimeSpan RetryInterval = TimeSpan.FromSeconds(30);

	private readonly ConcurrentDictionary<string, FileSystemWatcher> _watchers = new();

	/// <summary>
	/// 再試行待ちのフォルダー。値は、監視の途中で止まった（再開までの変更を取りこぼした）場合に <see cref="StoppedWhileWatching"/>
	/// </summary>
	private readonly ConcurrentDictionary<string, byte> _pendingPaths = new();

	/// <summary>
	/// 再試行待ちのフォルダーのうち、起動時から監視できていないもの
	/// </summary>
	private const byte NotStartedYet = 0;

	/// <summary>
	/// 再試行待ちのフォルダーのうち、監視の途中で止まったもの
	/// </summary>
	private const byte StoppedWhileWatching = 1;

	private readonly Lock _lock = new();
	private readonly ILogger _logger;
	private readonly Action<string> _onFileDeleted;
	private readonly Action<string, string> _onFileRenamed;
	private readonly Action<string> _onFileCreated;
	private readonly Action<string> _onFileChanged;
	private readonly Action<string> _onEventsLost;
	private readonly Action<Exception> _onError;
	private readonly Timer _retryTimer;
	private bool _disposed;

	/// <summary>
	/// FileSystemWatcherManagerクラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="logger">ロガー</param>
	/// <param name="onFileDeleted">ファイル削除時のコールバック</param>
	/// <param name="onFileRenamed">ファイルリネーム時のコールバック</param>
	/// <param name="onFileCreated">ファイル作成時のコールバック</param>
	/// <param name="onFileChanged">ファイル変更時のコールバック</param>
	/// <param name="onEventsLost">変更の通知を取りこぼしたフォルダー（バッファーのあふれ、監視の停止からの再開）を受け取るコールバック</param>
	/// <param name="onError">エラー発生時のコールバック</param>
	public FileSystemWatcherManager(
		ILogger logger,
		Action<string> onFileDeleted,
		Action<string, string> onFileRenamed,
		Action<string> onFileCreated,
		Action<string> onFileChanged,
		Action<string> onEventsLost,
		Action<Exception> onError) {
		this._logger = logger;
		this._onFileDeleted = onFileDeleted;
		this._onFileRenamed = onFileRenamed;
		this._onFileCreated = onFileCreated;
		this._onFileChanged = onFileChanged;
		this._onEventsLost = onEventsLost;
		this._onError = onError;
		this._retryTimer = new Timer(_ => this.RetryPendingWatchers(), null, RetryInterval, RetryInterval);
	}

	/// <summary>
	/// 指定されたパスのディレクトリ監視を開始します。開始できない場合は再試行待ちにします。
	/// </summary>
	/// <param name="path">監視対象パス</param>
	public void AddWatcher(string path) {
		if (string.IsNullOrWhiteSpace(path)) {
			return;
		}
		lock (this._lock) {
			if (this._disposed || this._watchers.ContainsKey(path)) {
				return;
			}
			if (!this.TryStartWatcher(path)) {
				this._pendingPaths.TryAdd(path, NotStartedYet);
			}
		}
	}

	/// <summary>
	/// 指定されたパスのディレクトリ監視を停止・削除します（再試行待ちからも外します）。
	/// </summary>
	/// <param name="path">監視停止パス</param>
	public void RemoveWatcher(string path) {
		lock (this._lock) {
			this._pendingPaths.TryRemove(path, out _);
			if (this._watchers.TryRemove(path, out var watcher)) {
				this.DisposeWatcher(watcher);
			}
		}
	}

	/// <summary>
	/// 指定されたパスを監視中かどうかを取得します。
	/// </summary>
	/// <param name="path">対象パス</param>
	/// <returns>監視中の場合は true</returns>
	internal bool IsWatching(string path) {
		return this._watchers.ContainsKey(path);
	}

	/// <summary>
	/// 指定されたパスが監視の再試行待ちかどうかを取得します。
	/// </summary>
	/// <param name="path">対象パス</param>
	/// <returns>再試行待ちの場合は true</returns>
	internal bool IsPending(string path) {
		return this._pendingPaths.ContainsKey(path);
	}

	/// <summary>
	/// 再試行待ちのフォルダーについて、監視の再開を試みます。
	/// 監視の途中で止まっていたフォルダーは、止まっていた間の変更を取りこぼしているため、再開後に <c>onEventsLost</c> へ通知します。
	/// </summary>
	internal void RetryPendingWatchers() {
		var resumedAfterStop = new List<string>();
		try {
			lock (this._lock) {
				if (this._disposed) {
					return;
				}
				foreach (var (path, state) in this._pendingPaths) {
					if (this.TryStartWatcher(path)) {
						this._pendingPaths.TryRemove(path, out _);
						this._logger.LogInformation("Resumed watching {Path}", path);
						if (state == StoppedWhileWatching) {
							resumedAfterStop.Add(path);
						}
					}
				}
			}
		} catch (Exception ex) {
			this._logger.LogError(ex, "Failed to retry file system watchers");
		}

		// コールバックはロックの外で呼び、監視の追加・削除と互いに待たないようにする
		foreach (var path in resumedAfterStop) {
			this.NotifyEventsLost(path);
		}
	}

	/// <summary>
	/// 監視のエラーを処理します。バッファオーバーフロー以外のエラーでは監視が止まるため、破棄して再試行待ちにします。
	/// バッファオーバーフローでは変更の通知を取りこぼしているため、<c>onEventsLost</c> へフォルダーを通知します。
	/// </summary>
	/// <param name="path">エラーが発生した監視のパス</param>
	/// <param name="ex">発生した例外</param>
	internal void HandleWatcherFailure(string path, Exception ex) {
		if (ex is InternalBufferOverflowException) {
			this._logger.LogWarning(ex, "File system watcher buffer overflowed. Reconciling the folder: {Path}", path);
			this.NotifyEventsLost(path);
		} else {
			this._logger.LogWarning(ex, "File system watcher stopped. Will retry: {Path}", path);
			lock (this._lock) {
				if (!this._disposed && this._watchers.TryRemove(path, out var watcher)) {
					this.DisposeWatcher(watcher);
					this._pendingPaths[path] = StoppedWhileWatching;
				}
			}
		}
		this._onError(ex);
	}

	/// <summary>
	/// 変更の通知を取りこぼしたフォルダーを通知します。破棄後や、監視を外したフォルダーは通知しません。
	/// </summary>
	/// <param name="path">監視のパス</param>
	private void NotifyEventsLost(string path) {
		if (this._disposed || !this._watchers.ContainsKey(path)) {
			return;
		}
		try {
			this._onEventsLost(path);
		} catch (Exception ex) {
			this._logger.LogError(ex, "Failed to handle lost file system events: {Path}", path);
		}
	}

	/// <summary>
	/// Watcher を生成して監視を開始します。
	/// </summary>
	/// <param name="path">監視対象パス</param>
	/// <returns>開始できた場合は true</returns>
	private bool TryStartWatcher(string path) {
		if (!Directory.Exists(path)) {
			return false;
		}

		FileSystemWatcher? watcher = null;
		try {
			// 生成直後に例外が起きても catch で破棄できるよう、生成したインスタンスを外側の変数にも保持する
			var created = new FileSystemWatcher(path) {
				IncludeSubdirectories = true,
				NotifyFilter = NotifyFilters.FileName | NotifyFilters.DirectoryName | NotifyFilters.LastWrite | NotifyFilters.Size,
				InternalBufferSize = 65536 // OS最大値 (64KB) を設定してイベント溢れを防ぐ
			};
			watcher = created;
			watcher.Deleted += this.OnFileDeleted;
			watcher.Renamed += this.OnFileRenamed;
			watcher.Created += this.OnFileCreated;
			watcher.Changed += this.OnFileChanged;
			watcher.Error += this.OnWatcherError;
			watcher.EnableRaisingEvents = true;

			this._watchers[path] = watcher;
			return true;
		} catch (Exception ex) {
			this._logger.LogError(ex, "Failed to start watching {Path}", path);
			if (watcher != null) {
				this.DisposeWatcher(watcher);
			}
			return false;
		}
	}

	/// <summary>
	/// 個々のWatcherのリソースを解放します。
	/// </summary>
	/// <param name="watcher">解放対象のFileSystemWatcher</param>
	private void DisposeWatcher(FileSystemWatcher watcher) {
		try {
			watcher.EnableRaisingEvents = false;
		} catch (Exception ex) {
			// 監視対象が消えている場合などに失敗することがあるが、破棄は続ける
			this._logger.LogDebug(ex, "Failed to stop watcher {Path}", watcher.Path);
		}
		watcher.Deleted -= this.OnFileDeleted;
		watcher.Renamed -= this.OnFileRenamed;
		watcher.Created -= this.OnFileCreated;
		watcher.Changed -= this.OnFileChanged;
		watcher.Error -= this.OnWatcherError;
		watcher.Dispose();
	}

	private void OnFileDeleted(object sender, FileSystemEventArgs e) {
		this._onFileDeleted(e.FullPath);
	}

	private void OnFileRenamed(object sender, RenamedEventArgs e) {
		this._onFileRenamed(e.OldFullPath, e.FullPath);
	}

	private void OnFileCreated(object sender, FileSystemEventArgs e) {
		this._onFileCreated(e.FullPath);
	}

	private void OnFileChanged(object sender, FileSystemEventArgs e) {
		this._onFileChanged(e.FullPath);
	}

	private void OnWatcherError(object sender, ErrorEventArgs e) {
		var path = (sender as FileSystemWatcher)?.Path;
		var ex = e.GetException();
		if (path is null) {
			this._onError(ex);
			return;
		}
		this.HandleWatcherFailure(path, ex);
	}

	/// <summary>
	/// すべてのWatcherを停止してリソースを解放します。
	/// </summary>
	public void Dispose() {
		lock (this._lock) {
			if (this._disposed) {
				return;
			}
			this._disposed = true;
			this._retryTimer.Dispose();
			foreach (var watcher in this._watchers.Values) {
				this.DisposeWatcher(watcher);
			}
			this._watchers.Clear();
			this._pendingPaths.Clear();
		}
	}
}