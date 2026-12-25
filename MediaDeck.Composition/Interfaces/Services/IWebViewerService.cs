using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Objects;

namespace MediaDeck.Composition.Interfaces.Services;

/// <summary>
/// 同一 LAN 内のスマートフォン・タブレットのブラウザからライブラリを閲覧する Web ビューアのサーバーを管理するサービス。
/// </summary>
/// <remarks>
/// サーバーは <see cref="StartAsync"/> で開始し、<see cref="StopAsync"/> で停止します。
/// 稼働中にポート番号・HTTPS・証明書の設定が変わった場合は開始し直し、PIN・ドメイン名・QR コードのホストの設定は即座に反映します。
/// </remarks>
public interface IWebViewerService {
	/// <summary>
	/// サーバーの稼働状態
	/// </summary>
	public ReadOnlyReactiveProperty<WebViewerServerState> State {
		get;
	}

	/// <summary>
	/// 接続情報。稼働中以外は <c>null</c>
	/// </summary>
	public ReadOnlyReactiveProperty<WebViewerAccessInfo?> AccessInfo {
		get;
	}

	/// <summary>
	/// 開始に失敗した理由（表示用に翻訳済み）。失敗していない場合は <c>null</c>
	/// </summary>
	public ReadOnlyReactiveProperty<string?> ErrorMessage {
		get;
	}

	/// <summary>
	/// HTTPS で使う証明書の情報。設定されていない、または証明書ストアに見つからない場合は <c>null</c>
	/// </summary>
	public ReadOnlyReactiveProperty<WebViewerCertificateInfo?> Certificate {
		get;
	}

	/// <summary>
	/// 閲覧した端末の一覧（最後のアクセスが新しい順）
	/// </summary>
	public ReadOnlyReactiveProperty<IReadOnlyList<WebViewerDevice>> Devices {
		get;
	}

	/// <summary>
	/// 設定への追従を開始し、「MediaDeck の起動時に開始する」設定が有効であればサーバーを開始します。アプリの起動時に 1 回だけ呼び出します。
	/// </summary>
	public void Initialize();

	/// <summary>
	/// サーバーを開始します。稼働中の場合は何もしません。
	/// </summary>
	/// <returns>開始処理を表すタスク。開始に失敗した場合も例外は送出せず、<see cref="State"/> と <see cref="ErrorMessage"/> に反映します</returns>
	public Task StartAsync();

	/// <summary>
	/// サーバーを停止します。アプリの終了時にも呼び出します。
	/// </summary>
	/// <returns>停止処理を表すタスク</returns>
	public Task StopAsync();

	/// <summary>
	/// アクセストークンと PIN を作り直し、接続済みの端末をすべて切断します。
	/// </summary>
	public void RegenerateCredentials();

	/// <summary>
	/// 指定した端末をログアウトさせます。もう一度見るには、PIN か QR コードでのログインが必要になります。
	/// </summary>
	/// <param name="deviceId">端末の ID</param>
	public void DisconnectDevice(Guid deviceId);

	/// <summary>
	/// この PC のドメイン名・IP アドレスを対象にした自己署名証明書を作成し、HTTPS で使う証明書に設定します。
	/// </summary>
	/// <returns>作成した証明書の情報</returns>
	public Task<WebViewerCertificateInfo> GenerateCertificateAsync();

	/// <summary>
	/// 証明書のファイルを読み込み、HTTPS で使う証明書に設定します。
	/// </summary>
	/// <param name="certificatePath">証明書のファイル（PFX / PKCS#12、または PEM）のパス</param>
	/// <param name="privateKeyPath">秘密鍵の PEM ファイルのパス。PFX の場合や、証明書のファイルに秘密鍵が含まれる場合は <c>null</c></param>
	/// <param name="password">ファイルのパスワード。ない場合は <c>null</c></param>
	/// <returns>設定した証明書の情報</returns>
	/// <exception cref="Exception">ファイルを読み込めない、パスワードが違う、秘密鍵がないなどで設定できなかった場合</exception>
	public Task<WebViewerCertificateInfo> ImportCertificateAsync(string certificatePath, string? privateKeyPath, string? password);

	/// <summary>
	/// 証明書のファイルとは別に、秘密鍵のファイルを選ぶ必要があるかどうかを判定します。
	/// </summary>
	/// <param name="certificatePath">証明書のファイルのパス</param>
	/// <returns>PEM 形式で、ファイル内に秘密鍵が含まれない場合は true</returns>
	public bool RequiresPrivateKeyFile(string certificatePath);

	/// <summary>
	/// 設定するドメイン名をこの PC から名前解決し、この PC の LAN 内の IP アドレスを指しているかどうかを確認します。
	/// </summary>
	/// <remarks>
	/// リバースプロキシを使う構成や、スマートフォン側だけで名前解決する構成では一致しないのが正常なため、結果は警告の表示にだけ使います。
	/// 名前解決の失敗や時間切れは例外ではなく <see cref="WebViewerHostNameCheckStatus.NotResolved"/> として返します。
	/// </remarks>
	/// <param name="hostName">ドメイン名（正しくない場合や空の場合は確認しない）</param>
	/// <param name="cancellationToken">キャンセルトークン</param>
	/// <returns>確認の結果</returns>
	public Task<WebViewerHostNameCheckResult> CheckHostNameAsync(string hostName, CancellationToken cancellationToken);
}