using MediaDeck.Composition.Objects;

namespace MediaDeck.Composition.Interfaces.Services;

/// <summary>
/// パッケージャー（Velopack等）を介した更新パッケージの確認・ダウンロード・適用を抽象化するインターフェース
/// </summary>
public interface IUpdatePackageInstaller {
	/// <summary>
	/// 現在の実行環境が自動更新パッケージの適用に対応したインストール状態（Velopack環境等）であるかどうかを取得します。
	/// </summary>
	public bool IsAutoUpdateInstalled {
		get;
	}

	/// <summary>
	/// 更新フィードを確認し、利用可能な更新パッケージ情報を取得します。
	/// </summary>
	/// <param name="cancellationToken">キャンセルトークン</param>
	/// <returns>新しいパッケージが存在する場合はその情報、存在しない場合は <c>null</c></returns>
	public Task<UpdatePackageInfo?> CheckForUpdatesAsync(CancellationToken cancellationToken = default);

	/// <summary>
	/// 今回の起動時点での、前回の更新の結果（適用して再起動したか、適用されずに残っているか）を取得します。
	/// </summary>
	/// <returns>前回の更新の結果</returns>
	public UpdateLaunchStatus GetLaunchStatus();

	/// <summary>
	/// 直近で確認された更新パッケージをダウンロードします。
	/// </summary>
	/// <param name="progress">0〜100 の進捗率を受け取るコールバック</param>
	/// <param name="cancellationToken">キャンセルトークン</param>
	/// <returns>ダウンロードした更新パッケージ。<see cref="ApplyUpdatesAndRestartAsync"/> にそのまま渡す。</returns>
	public Task<DownloadedUpdate> DownloadUpdatesAsync(Action<int>? progress = null, CancellationToken cancellationToken = default);

	/// <summary>
	/// ダウンロード済みの更新パッケージの適用および再起動を実行します。
	/// ダウンロード後に更新確認が行われても、ダウンロードしたものと同じ更新を適用します。
	/// </summary>
	/// <param name="downloadedUpdate"><see cref="DownloadUpdatesAsync"/> が返した更新パッケージ</param>
	/// <param name="cancellationToken">キャンセルトークン</param>
	public Task ApplyUpdatesAndRestartAsync(DownloadedUpdate downloadedUpdate, CancellationToken cancellationToken = default);
}