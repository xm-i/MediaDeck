using GenJsonConfig.Attributes;

namespace MediaDeck.Composition.Stores.Config.Model;

/// <summary>
/// LAN 内 Web ビューアの設定モデル
/// </summary>
[Inject(InjectServiceLifetime.Singleton)]
[GenerateJsonConfigDto]
public class WebViewerConfigModel {
	/// <summary>
	/// 既定の待ち受けポート番号
	/// </summary>
	public const int DefaultPort = 5288;

	/// <summary>
	/// HTTP の標準のポート番号。URL にポート番号を書かずに接続できるよう、例外的に指定できる
	/// </summary>
	public const int HttpDefaultPort = 80;

	/// <summary>
	/// HTTPS の標準のポート番号。URL にポート番号を書かずに接続できるよう、例外的に指定できる
	/// </summary>
	public const int HttpsDefaultPort = 443;

	/// <summary>
	/// 指定できるポート番号の範囲の下限（<see cref="HttpDefaultPort"/> と <see cref="HttpsDefaultPort"/> を除き、ウェルノウンポートは避ける）
	/// </summary>
	public const int MinPort = 1024;

	/// <summary>
	/// 指定できるポート番号の上限
	/// </summary>
	public const int MaxPort = 65535;

	/// <summary>
	/// ドメイン名の長さの上限（DNS の仕様上の上限）
	/// </summary>
	public const int MaxHostNameLength = 253;

	/// <summary>
	/// MediaDeck の起動時にサーバーを開始するかどうか
	/// </summary>
	public ReactiveProperty<bool> StartOnLaunch {
		get;
	} = new(false);

	/// <summary>
	/// 待ち受けポート番号
	/// </summary>
	public ReactiveProperty<int> Port {
		get;
	} = new(DefaultPort);

	/// <summary>
	/// 閲覧に PIN（または QR コードによるログイン）を必須にするかどうか。無効の場合は URL を知っている LAN 内の端末から閲覧できる
	/// </summary>
	public ReactiveProperty<bool> IsPinRequired {
		get;
	} = new(false);

	/// <summary>
	/// 端末から閲覧している間、PC を自動でスリープさせないかどうか
	/// </summary>
	public ReactiveProperty<bool> KeepAwakeWhileViewing {
		get;
	} = new(true);

	/// <summary>
	/// HTTPS で待ち受けるかどうか
	/// </summary>
	public ReactiveProperty<bool> UseHttps {
		get;
	} = new(false);

	/// <summary>
	/// HTTPS で使う証明書の拇印。証明書は現在のユーザーの Windows 証明書ストア（個人）に保存する。未設定の場合は空文字
	/// </summary>
	public ReactiveProperty<string> CertificateThumbprint {
		get;
	} = new(string.Empty);

	/// <summary>
	/// 接続先として案内するドメイン名（自前の DNS サーバーや hosts ファイルで名前を付けている場合）。未設定の場合は空文字
	/// </summary>
	public ReactiveProperty<string> HostName {
		get;
	} = new(string.Empty);

	/// <summary>
	/// QR コードに使うホスト（ドメイン名または IP アドレス）。未設定、または現在使えない場合は自動で選ぶ
	/// </summary>
	public ReactiveProperty<string> QrCodeHost {
		get;
	} = new(string.Empty);

	/// <summary>
	/// 指定されたポート番号を設定できるかどうかを判定します。
	/// HTTP・HTTPS の標準のポート番号と、<see cref="MinPort"/>～<see cref="MaxPort"/> の範囲を設定できます。
	/// </summary>
	/// <param name="port">ポート番号</param>
	/// <returns>設定できる場合は true</returns>
	public static bool IsValidPort(int port) {
		return port is HttpDefaultPort or HttpsDefaultPort or (>= MinPort and <= MaxPort);
	}

	/// <summary>
	/// 入力されたドメイン名を検証し、比較しやすい形（前後の空白・末尾のドットを除いた小文字）にそろえます。
	/// </summary>
	/// <remarks>
	/// URL のホスト部分にそのまま使うため、スキームやポート番号を含むものと IPv6 アドレスは受け付けません。
	/// </remarks>
	/// <param name="value">入力値</param>
	/// <param name="hostName">そろえたドメイン名。空の入力の場合は空文字</param>
	/// <returns>空、またはドメイン名・IPv4 アドレスとして正しい場合は true</returns>
	public static bool TryNormalizeHostName(string? value, out string hostName) {
		var trimmed = (value ?? string.Empty).Trim().TrimEnd('.').ToLowerInvariant();
		if (trimmed.Length == 0) {
			hostName = string.Empty;
			return true;
		}
		if (trimmed.Length <= MaxHostNameLength && Uri.CheckHostName(trimmed) is UriHostNameType.Dns or UriHostNameType.IPv4) {
			hostName = trimmed;
			return true;
		}
		hostName = string.Empty;
		return false;
	}
}