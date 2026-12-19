namespace MediaDeck.Composition.Objects;

/// <summary>
/// スマートフォン等から LAN 内 Web ビューアへ接続するための情報
/// </summary>
/// <param name="Port">待ち受けポート番号</param>
/// <param name="UseHttps">HTTPS で待ち受けているかどうか</param>
/// <param name="Hosts">接続先として案内できるホスト（設定したドメイン名、この PC の LAN 内 IP アドレスの順）。見つからない場合は空</param>
/// <param name="QrCodeHost">QR コードに使うホスト。<paramref name="Hosts"/> が空の場合は <c>null</c></param>
/// <param name="BaseUrls"><paramref name="Hosts"/> ごとの接続先 URL（アクセストークンを含まない）</param>
/// <param name="QrCodeUrl">QR コードに埋め込む接続先 URL。PIN が必須の場合はアクセストークンを含む。ホストがない場合は <c>null</c></param>
/// <param name="QrCodePng"><paramref name="QrCodeUrl"/> を表す QR コードの PNG 画像。ホストがない場合は <c>null</c></param>
/// <param name="IsPinRequired">閲覧に PIN（または QR コードによるログイン）が必要かどうか</param>
/// <param name="Pin">URL を手入力して接続する場合に入力する PIN</param>
/// <param name="IsQrCodeHostCoveredByCertificate">HTTPS の場合に、QR コードのホストが証明書の対象に含まれているかどうか。HTTP の場合は常に true</param>
public sealed record WebViewerAccessInfo(
	int Port,
	bool UseHttps,
	IReadOnlyList<string> Hosts,
	string? QrCodeHost,
	IReadOnlyList<string> BaseUrls,
	string? QrCodeUrl,
	byte[]? QrCodePng,
	bool IsPinRequired,
	string Pin,
	bool IsQrCodeHostCoveredByCertificate);