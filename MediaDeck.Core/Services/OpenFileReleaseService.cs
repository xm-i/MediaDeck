using MediaDeck.Composition.Interfaces.Threading;
using Microsoft.Extensions.Logging;

namespace MediaDeck.Core.Services;

/// <summary>
/// ファイルを開いたままにする部品の登録を持ち、名前の変更などの前に閉じさせる <see cref="IOpenFileReleaseService"/> の実装。
/// </summary>
/// <param name="uiDispatcher">閉じる処理を UI スレッドで行うためのディスパッチャー。</param>
/// <param name="logger">ロガー。</param>
[Inject(InjectServiceLifetime.Singleton, typeof(IOpenFileReleaseService))]
public class OpenFileReleaseService(IUiDispatcher uiDispatcher, ILogger<OpenFileReleaseService> logger) : IOpenFileReleaseService {
	private readonly IUiDispatcher _uiDispatcher = uiDispatcher;
	private readonly ILogger<OpenFileReleaseService> _logger = logger;
	private readonly Lock _lock = new();
	private readonly LinkedList<Action<IReadOnlySet<string>>> _handlers = [];

	/// <inheritdoc />
	public IDisposable Register(Action<IReadOnlySet<string>> closeFiles) {
		ArgumentNullException.ThrowIfNull(closeFiles);
		var node = new LinkedListNode<Action<IReadOnlySet<string>>>(closeFiles);
		lock (this._lock) {
			this._handlers.AddLast(node);
		}
		return Disposable.Create(() => {
			lock (this._lock) {
				node.List?.Remove(node);
			}
		});
	}

	/// <inheritdoc />
	public async Task ReleaseAsync(IEnumerable<string> filePaths) {
		var paths = filePaths.ToHashSet(StringComparer.OrdinalIgnoreCase);
		Action<IReadOnlySet<string>>[] handlers;
		lock (this._lock) {
			handlers = [.. this._handlers];
		}
		if (paths.Count == 0 || handlers.Length == 0) {
			return;
		}
		try {
			await this._uiDispatcher.RunAsync(() => {
				foreach (var closeFiles in handlers) {
					try {
						closeFiles(paths);
					} catch (Exception ex) {
						this._logger.LogError(ex, "開いているファイルを閉じられませんでした。");
					}
				}
			}).ConfigureAwait(false);
		} catch (InvalidOperationException ex) {
			// アプリの終了中で、UI スレッドが処理を受け付けない
			this._logger.LogWarning(ex, "開いているファイルを閉じる処理を始められませんでした。");
		}
	}
}