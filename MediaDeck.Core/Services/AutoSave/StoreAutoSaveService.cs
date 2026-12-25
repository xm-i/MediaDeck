using MediaDeck.Common.Base;
using MediaDeck.Composition.Interfaces.Threading;
using MediaDeck.Core.Stores.Config;
using MediaDeck.Core.Stores.State;
using Microsoft.Extensions.Logging;

namespace MediaDeck.Core.Services.AutoSave;

/// <summary>
/// 起動中に設定と状態の変更を一定間隔で保存し、異常終了や強制終了で失われる変更を直前の数秒分に抑えるサービス
/// </summary>
[Inject(InjectServiceLifetime.Singleton)]
public class StoreAutoSaveService : ServiceBase {
	/// <summary>
	/// 変更の有無を確かめる間隔
	/// </summary>
	public static readonly TimeSpan SaveInterval = TimeSpan.FromSeconds(5);

	private readonly IStateStore _stateStore;
	private readonly IConfigStore _configStore;
	private readonly IUiDispatcher _uiDispatcher;
	private readonly ILogger<StoreAutoSaveService> _logger;
	private readonly CancellationTokenSource _cts;

	/// <summary>
	/// <see cref="StoreAutoSaveService"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="stateStore">状態ストア</param>
	/// <param name="configStore">設定ストア</param>
	/// <param name="uiDispatcher">UI スレッドで処理を実行するディスパッチャー</param>
	/// <param name="logger">ロガー</param>
	public StoreAutoSaveService(IStateStore stateStore, IConfigStore configStore, IUiDispatcher uiDispatcher, ILogger<StoreAutoSaveService> logger) {
		this._stateStore = stateStore;
		this._configStore = configStore;
		this._uiDispatcher = uiDispatcher;
		this._logger = logger;
		this._cts = new CancellationTokenSource().AddTo(this.CompositeDisposable);
	}

	/// <summary>
	/// 自動保存を開始します。
	/// </summary>
	public void Start() {
		_ = this.RunAsync(this._cts.Token);
	}

	/// <summary>
	/// 自動保存を停止します。UI スレッドで呼び出すと、戻ったあとに新しく内容を写し取ることはありません。
	/// </summary>
	public void Stop() {
		this._cts.Cancel();
	}

	/// <summary>
	/// 設定と状態を、変更があれば保存します。
	/// </summary>
	/// <param name="cancellationToken">キャンセルトークン</param>
	/// <returns>非同期処理を表すタスク</returns>
	internal async Task SaveOnceAsync(CancellationToken cancellationToken) {
		var saveTask = Task.CompletedTask;
		// 設定と状態は UI スレッドで書き換えられるため、途中の内容を保存しないよう同じスレッドで写し取る。
		// ファイルへの書き込みはバックグラウンドで行われる
		await this._uiDispatcher.RunAsync(() => {
			if (!cancellationToken.IsCancellationRequested) {
				saveTask = Task.WhenAll(this._stateStore.AutoSaveAsync(), this._configStore.AutoSaveAsync());
			}
		}).ConfigureAwait(false);
		await saveTask.ConfigureAwait(false);
	}

	/// <summary>
	/// <see cref="SaveInterval"/> ごとに保存します。
	/// </summary>
	/// <param name="cancellationToken">キャンセルトークン</param>
	/// <returns>非同期処理を表すタスク</returns>
	private async Task RunAsync(CancellationToken cancellationToken) {
		try {
			using var timer = new PeriodicTimer(SaveInterval);
			while (await timer.WaitForNextTickAsync(cancellationToken).ConfigureAwait(false)) {
				await this.SaveOnceAsync(cancellationToken).ConfigureAwait(false);
			}
		} catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) {
			// 終了時のキャンセルは正常終了として扱う
		} catch (Exception ex) {
			this._logger.LogError(ex, "自動保存を続けられないため停止しました。");
		}
	}
}