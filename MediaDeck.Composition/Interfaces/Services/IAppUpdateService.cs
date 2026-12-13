using MediaDeck.Composition.Objects;

namespace MediaDeck.Composition.Interfaces.Services;

/// <summary>
/// アプリケーションの新バージョン確認を行うサービスインターフェース
/// </summary>
public interface IAppUpdateService {
	/// <summary>
	/// 利用可能な新しいバージョンの情報（存在しない、または未確認の場合は null）
	/// </summary>
	public ReadOnlyReactiveProperty<AppUpdateInfo?> AvailableUpdate {
		get;
	}

	/// <summary>
	/// 更新確認を実行中かどうか
	/// </summary>
	public ReadOnlyReactiveProperty<bool> IsChecking {
		get;
	}

	/// <summary>
	/// 現在の実行環境で更新の確認に対応しているかどうか（サイドロードした MSIX などは非対応）
	/// </summary>
	public bool IsUpdateCheckSupported {
		get;
	}

	/// <summary>
	/// 現在の実行環境でアプリ内からの自動更新（ダウンロード・適用・再起動）に対応しているかどうか
	/// </summary>
	public bool IsAutoUpdateSupported {
		get;
	}

	/// <summary>
	/// 更新インストールの進行状態
	/// </summary>
	public ReadOnlyReactiveProperty<AppUpdateInstallState> InstallState {
		get;
	}

	/// <summary>
	/// 直近の更新のダウンロードまたは適用に失敗した理由（失敗していない場合は <see cref="AppUpdateFailureReason.None"/>）
	/// </summary>
	public ReadOnlyReactiveProperty<AppUpdateFailureReason> FailureReason {
		get;
	}

	/// <summary>
	/// 更新パッケージのダウンロード進捗率（0〜100）
	/// </summary>
	public ReadOnlyReactiveProperty<int> DownloadProgress {
		get;
	}

	/// <summary>
	/// 最新バージョンの確認を実行します。
	/// </summary>
	/// <param name="cancellationToken">キャンセルトークン</param>
	/// <returns>更新確認の結果</returns>
	public Task<UpdateCheckResult> CheckForUpdatesAsync(CancellationToken cancellationToken = default);

	/// <summary>
	/// 更新パッケージをダウンロードし、適用および再起動を実行します。
	/// </summary>
	/// <param name="cancellationToken">キャンセルトークン</param>
	/// <returns>ダウンロードおよび適用の実行結果</returns>
	public Task<UpdateInstallResult> DownloadAndApplyUpdateAsync(CancellationToken cancellationToken = default);

	/// <summary>
	/// 実行中の更新ダウンロードをキャンセルします。
	/// </summary>
	public void CancelInstall();
}