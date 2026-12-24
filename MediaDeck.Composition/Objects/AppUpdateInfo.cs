namespace MediaDeck.Composition.Objects;

/// <summary>
/// 利用可能なアプリケーション更新情報
/// </summary>
public record AppUpdateInfo {
	/// <summary>
	/// GitHubリリースのタグ名（例: v1.2.0）
	/// </summary>
	public required string TagName {
		get;
		init;
	}

	/// <summary>
	/// 正規化された最新バージョンの表示文字列（例: 1.2.0）
	/// </summary>
	public required string VersionText {
		get;
		init;
	}

	/// <summary>
	/// 現在のアプリケーションバージョンの表示文字列（例: 1.1.0）
	/// </summary>
	public required string CurrentVersionText {
		get;
		init;
	}

	/// <summary>
	/// リリースタイトル
	/// </summary>
	public required string ReleaseName {
		get;
		init;
	}

	/// <summary>
	/// リリースノート本文
	/// </summary>
	public required string ReleaseNotes {
		get;
		init;
	}

	/// <summary>
	/// リリースページのURL
	/// </summary>
	public required string HtmlUrl {
		get;
		init;
	}

	/// <summary>
	/// 公開日時
	/// </summary>
	public DateTimeOffset? PublishedAt {
		get;
		init;
	}

	/// <summary>
	/// この更新が、利用者がスキップしたバージョンのものかどうかを判定します。
	/// </summary>
	/// <param name="skippedVersion">スキップしたバージョン（未設定は空文字）</param>
	/// <returns>スキップしたバージョンの場合は <c>true</c></returns>
	public bool IsSkippedVersion(string? skippedVersion) {
		return !string.IsNullOrWhiteSpace(this.VersionText)
			&& string.Equals(this.VersionText, skippedVersion, StringComparison.Ordinal);
	}
}

/// <summary>
/// 更新確認の結果ステータス
/// </summary>
public enum UpdateCheckStatus {
	/// <summary>
	/// 現在のバージョンが最新です。
	/// </summary>
	UpToDate,

	/// <summary>
	/// 新しいバージョンが利用可能です。
	/// </summary>
	UpdateAvailable,

	/// <summary>
	/// 現在の実行形態ではアプリ内更新確認に対応していません。
	/// </summary>
	NotSupported,

	/// <summary>
	/// 更新確認に失敗しました。
	/// </summary>
	Failed,
}

/// <summary>
/// 更新確認の結果
/// </summary>
/// <param name="Status">確認結果ステータス</param>
/// <param name="UpdateInfo">利用可能な更新情報（更新がある場合のみ）</param>
/// <param name="FailureReason">失敗した理由（<see cref="UpdateCheckStatus.Failed"/> の場合のみ）</param>
public record UpdateCheckResult(UpdateCheckStatus Status, AppUpdateInfo? UpdateInfo = null, AppUpdateFailureReason FailureReason = AppUpdateFailureReason.None);

/// <summary>
/// パッケージャー（Velopack / Microsoft Store 等）から取得した利用可能な更新パッケージ情報
/// </summary>
public record UpdatePackageInfo {
	/// <summary>
	/// 更新先のバージョン（Microsoft Store 等で事前取得できない場合は <c>null</c>）
	/// </summary>
	public Version? Version {
		get;
		init;
	}

	/// <summary>
	/// 表示用のバージョン文字列（例: 1.2.0。事前取得できない場合は <c>null</c>）
	/// </summary>
	public string? VersionText {
		get;
		init;
	}

	/// <summary>
	/// パッケージに埋め込まれたリリースノート本文
	/// </summary>
	public string ReleaseNotes {
		get;
		init;
	} = string.Empty;

	/// <summary>
	/// 手動確認・フォールバック用のカスタムページURL（Microsoft Store 製品ページURI等。未指定時は GitHub Releases URL を使用）
	/// </summary>
	public string? CustomDownloadPageUrl {
		get;
		init;
	}
}

/// <summary>
/// アプリケーション更新インストールの進行状態
/// </summary>
public enum AppUpdateInstallState {
	/// <summary>
	/// 待機中
	/// </summary>
	Idle,

	/// <summary>
	/// 更新パッケージをダウンロード中
	/// </summary>
	Downloading,

	/// <summary>
	/// 更新を適用して再起動中
	/// </summary>
	Applying,

	/// <summary>
	/// 更新の適用を終え、プロセスの再起動を待っている（自動で終了しなかった場合は利用者に再起動を促す）
	/// </summary>
	RestartPending,

	/// <summary>
	/// ダウンロードまたは適用に失敗
	/// </summary>
	Failed,
}

/// <summary>
/// 更新のダウンロードまたは適用に失敗した理由
/// </summary>
public enum AppUpdateFailureReason {
	/// <summary>
	/// 失敗していない
	/// </summary>
	None,

	/// <summary>
	/// ネットワークに接続できない、または通信に失敗した
	/// </summary>
	Network,

	/// <summary>
	/// GitHub API の利用回数の上限に達した
	/// </summary>
	RateLimited,

	/// <summary>
	/// アプリの配置先に書き込めない
	/// </summary>
	InstallLocationNotWritable,

	/// <summary>
	/// ディスクの空き容量が足りない
	/// </summary>
	DiskFull,

	/// <summary>
	/// その他の理由
	/// </summary>
	Unknown,
}

/// <summary>
/// 今回の起動時点での、前回の更新の結果
/// </summary>
/// <param name="AppliedVersionText">更新を適用して再起動した場合は適用したバージョン（例: 1.2.0）、それ以外は <c>null</c></param>
/// <param name="UnappliedVersionText">ダウンロードしたのに適用されていない更新がある場合はそのバージョン、それ以外は <c>null</c></param>
public record UpdateLaunchStatus(string? AppliedVersionText, string? UnappliedVersionText) {
	/// <summary>
	/// 更新プログラムからの再起動と、適用待ちで残っている更新から、前回の更新の結果を判定します。
	/// </summary>
	/// <remarks>
	/// Velopack の更新プログラムは、適用に失敗したときも成功したときと同じ印を付けて元のバージョンを再起動する。
	/// そのため、適用待ちの更新が残っていれば、再起動の印があっても適用できなかったものとして扱う。
	/// </remarks>
	/// <param name="restartedVersionText">更新プログラムが再起動したアプリのバージョン。更新プログラムからの再起動でない場合は <c>null</c></param>
	/// <param name="pendingVersionText">今のバージョンより新しい、適用待ちの更新のバージョン。残っていない場合は <c>null</c></param>
	/// <returns>前回の更新の結果</returns>
	public static UpdateLaunchStatus Resolve(string? restartedVersionText, string? pendingVersionText) {
		return pendingVersionText != null
			? new UpdateLaunchStatus(null, pendingVersionText)
			: new UpdateLaunchStatus(restartedVersionText, null);
	}
}

/// <summary>
/// 更新ダウンロードおよび適用の実行結果ステータス
/// </summary>
public enum UpdateInstallStatus {
	/// <summary>
	/// 適用を開始し再起動処理へ移行
	/// </summary>
	AppliedAndRestarting,

	/// <summary>
	/// ユーザーまたはキャンセルトークンにより中断
	/// </summary>
	Canceled,

	/// <summary>
	/// 適用可能な更新が存在しない
	/// </summary>
	NotAvailable,

	/// <summary>
	/// 別の更新のダウンロードまたは適用が進行中のため、開始しなかった
	/// </summary>
	AlreadyInProgress,

	/// <summary>
	/// 現在の実行形態では自動更新非対応
	/// </summary>
	NotSupported,

	/// <summary>
	/// エラーにより失敗
	/// </summary>
	Failed,
}

/// <summary>
/// 更新ダウンロードおよび適用の実行結果
/// </summary>
/// <param name="Status">実行結果ステータス</param>
public record UpdateInstallResult(UpdateInstallStatus Status);