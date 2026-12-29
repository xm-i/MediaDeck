# Web ビューア（MediaDeck.WebViewer）の設計

本ドキュメントは、LAN 内のスマートフォン・タブレットのブラウザからライブラリを閲覧する **Web ビューア**（`MediaDeck.WebViewer`）の構成、アクセス制御、HTTPS 証明書管理、HTTP API、メディア変換、およびフロントエンドの仕組みをまとめたものです。

> 記載内容は `develop` ブランチ（コミット `508f803f` 時点）のコードに基づきます。実装を変更した場合は本ドキュメントも更新してください。

---

## 1. 構成とライフサイクル

### 1.1 プロジェクト構成と DI 登録

- **プロジェクト**: `MediaDeck.WebViewer/MediaDeck.WebViewer.csproj`（`net11.0`）
  - `<FrameworkReference Include="Microsoft.AspNetCore.App" />` を参照し、ASP.NET Core Minimal API / Kestrel をアプリ本体プロセス内でホストします（self-contained 配布時は共有フレームワークごと同梱されます）。
  - 主な NuGet パッケージ: `QRCoder`, `R3`
  - 参照プロジェクト: `AutoDiAttributes`, `MediaDeck.Common`, `MediaDeck.Composition`, `MediaDeck.Core`, `MediaDeck.MediaItemTypes`
  - テスト公開: `<InternalsVisibleTo Include="MediaDeck.Core.Tests" />`
- **DI 登録**: `MediaDeck/App.xaml.cs` の `BuildConfigureServices()` で `WebViewer.DIRegistration.AddGeneratedServices(serviceCollection)` を呼び出し、`[Inject(InjectServiceLifetime.Singleton, ...)]` により以下をシングルトン登録します。
  - `WebViewerService`（`IWebViewerService`）
  - `WebViewerMediaRepository`, `WebViewerSuggestionRepository`, `WebViewerLibraryRepository`, `WebViewerSortCatalog`
  - `BrowserImageConverter`, `HlsTranscoder`, `WebViewerCertificateStore`

### 1.2 公開契約と設定モデル

| 契約 / モデル | パス | 主な内容 |
| --- | --- | --- |
| `IWebViewerService` | `MediaDeck.Composition/Interfaces/Services/IWebViewerService.cs` | `State`（`WebViewerServerState`: `Stopped=0`, `Starting=1`, `Running=2`, `Failed=3`）、`AccessInfo`、`ErrorMessage`、`Certificate`、`Devices`、`Initialize()`、`StartAsync()`、`StopAsync()`、`RegenerateCredentials()`、`DisconnectDevice(Guid)`、`GenerateCertificateAsync()`、`ImportCertificateAsync(...)`、`RequiresPrivateKeyFile(string)`、`CheckHostNameAsync(...)` |
| `WebViewerConfigModel` | `MediaDeck.Composition/Stores/Config/Model/WebViewerConfigModel.cs` | `StartOnLaunch`（既定 `false`）、`Port`（`DefaultPort = 5288`）、`IsPinRequired`（`false`）、`KeepAwakeWhileViewing`（`true`）、`UseHttps`（`false`）、`CertificateThumbprint`（`""`）、`HostName`（`""`）、`QrCodeHost`（`""`） |

- **許可ポート（`IsValidPort`）**: `HttpDefaultPort (80)`, `HttpsDefaultPort (443)`, または `MinPort (1024)`～`MaxPort (65535)`。
- **ホスト名正規化（`TryNormalizeHostName`）**: 前後空白・末尾ドットを除去して小文字化し、`MaxHostNameLength = 253` 以内の `UriHostNameType.Dns` または IPv4 アドレスのみ許可します（スキーム・ポート・IPv6 は不可）。

### 1.3 起動・設定追従・停止フロー

- **初期化**: `MediaDeck/App.xaml.cs`（DB 初期化・ウィンドウ復元完了後）で `IWebViewerService.Initialize()` を 1 回呼び出し、設定購読（`EnsureSubscribed()`）の開始と `StartOnLaunch == true` 時の `StartAsync()` を行います。
- **排他制御（`WebViewerService`）**: 開始・停止は `SemaphoreSlim _lifecycleLock(1, 1)` で直列化し、`AccessInfo` の更新は `Lock _accessInfoLock` で保護します。
- **再起動なしで即時反映される設定**:
  - `IsPinRequired`
  - `KeepAwakeWhileViewing`
  - `HostName`（許可 Host 名一覧の更新と `AccessInfo` 再生成）
  - `QrCodeHost`
  - `CertificateThumbprint`（証明書情報表示の更新）
  - ネットワーク変化（`NetworkChange.NetworkAddressChanged` 発火時の `RefreshAccessInfo()` による QR コード URL 再生成）
- **サーバー再起動を伴う設定**: `Port`, `UseHttps`, `CertificateThumbprint` を `CombineLatest().DistinctUntilChanged().Skip(1).SubscribeAwait(..., AwaitOperation.ThrottleFirstLast, false)` で監視し、`_isRunRequested == true`（稼働中または開始失敗後）なら `StopServerAsync()` → `StartServerAsync()` を実行します。
- **起動時準備**: `StartServerAsync()` で `BrowserImageConverter.ClearCache()` と `HlsTranscoder.ClearCache()` を実行して起動し、初回動画再生時の遅延を抑えるために `HlsTranscoder.GetEncoderAsync` を先行開始します。
- **ポートエラー判定**: `IsPortUnavailable` が `AddressInUseException` または `SocketException`（`AddressAlreadyInUse` / `AccessDenied`）を再帰的に検出します。
- **終了処理**: `GracefulShutdownService.StopAsync` 内で、DB 書き込み停止（`DatabaseWrite`）および残存子プロセス終了（`KillExternalProcesses`）の**前**に、ワーカー群と並列で `StopAsync()` が呼ばれます（詳細は [background-worker.md](background-worker.md) および [data-and-lifecycle.md](data-and-lifecycle.md)）。`StopServerAsync()` は `server.DisposeAsync()` → 稼働中 `X509Certificate2` 破棄 → `_pageReader.CloseAll()` → 画像/HLS キャッシュ全削除の順に片付けます。`Dispose(bool)` にも未停止時 3 秒待機のフォールバックがあります。

### 1.4 Kestrel ホスティング

- **`WebViewerServer`**（`Server/WebViewerServer.cs`）:
  - `WebApplication.CreateSlimBuilder(new WebApplicationOptions { ContentRootPath = AppContext.BaseDirectory, EnvironmentName = Environments.Production })` を使用し、MSIX パッケージ版で作業ディレクトリが書き込み不可になる問題を避けます。
  - Kestrel 制限: `AddServerHeader = false`, `MaxRequestHeadersTotalSize = 16 * 1024`, `MaxRequestBodySize = 16 * 1024`, `ListenAnyIP(port, ...)`（証明書あり時は `listen.UseHttps(certificate)`）。
  - `ShutdownTimeout = TimeSpan.FromSeconds(2)`（`HostOptions.ShutdownTimeout` および `DisposeAsync()` の両方に適用し、長時間ストリーミング完了を待たず打ち切る）。
  - パイプラインは `WebViewerAccessMiddleware.InvokeAsync` → `WebViewerEndpoints.Map`。
- **`NoopHostLifetime`**（`Server/NoopHostLifetime.cs`）: コンソール既定の Ctrl+C / プロセス終了フックを無効化し、WinUI アプリ本体の終了処理との競合を防ぎます。
- **`ForwardingLoggerProvider`**（`Server/ForwardingLoggerProvider.cs`）: ASP.NET Core 側のログを `LogLevel.Warning` 以上に絞って本体の `ILoggerFactory`（Serilog）へ転送します（破棄時に本体側 `ILoggerFactory` は破棄しません）。

### 1.5 LAN IP 検出・ホスト名確認・QR コード

- **`LocalNetworkAddresses`**（`Network/LocalNetworkAddresses.cs`）: `OperationalStatus.Up` かつ `Loopback` / `Tunnel` 以外の NIC からプライベート IPv4（`10.0.0.0/8`, `172.16.0.0/12`, `192.168.0.0/16`）を収集し、`OrderCandidates` で IPv4 既定ゲートウェイ（`!= 0.0.0.0`）を持つアダプターを優先して並べ替えます。
- **URL 生成**: `Hosts` は `[正規化済み HostName（設定時）, ...LAN IPv4]` の順です。HTTP 80 / HTTPS 443 では URL からポート番号を省略します。`BaseUrls` はトークンを含まず、`QrCodeUrl` は `IsPinRequired == true` の場合のみ `?token=<AccessToken>` を付与します。
- **ホスト名確認（`CheckHostNameAsync`）**: タイムアウト 3 秒（`HostNameResolveTimeout`）で IPv4 名前解決を行い、LAN IP 一覧と比較して `NotChecked` / `Matched` / `NotResolved` / `Mismatched` を返します（警告表示専用であり、リバースプロキシ利用を妨げません）。
- **`QrCodeImageGenerator`**（`Qr/QrCodeImageGenerator.cs`）: `QRCoder` で誤り訂正レベル `ECCLevel.M`、`PixelsPerModule = 8` の PNG バイト列を生成します。

---

## 2. セキュリティとアクセス制御

### 2.1 ミドルウェアの処理順（`WebViewerAccessMiddleware`）

```mermaid
flowchart TD
    Req["HTTP リクエスト"] --> Lan{"LAN 限定チェック"}
    Lan -- "対象外" --> E403["403 Forbidden"]
    Lan -- "許可" --> Host{"Host ヘッダー検証<br/>(DNS Rebinding 対策)"}
    Host -- "不許可" --> E400["400 Bad Request"]
    Host -- "許可" --> Headers["セキュリティヘッダー / CSP 付与"]
    Headers --> Qr{"GET /?token=..."}
    Qr -- "有効トークン" --> Redirect["Cookie 発行 + 302 /"]
    Qr -- "通常" --> Pub{"公開パス?<br/>(静的 8 件 / strings / login)"}
    Pub -- "はい" --> NextPub["エンドポイントへ<br/>(/ で有効 Cookie は延長)"]
    Pub -- "いいえ" --> Auth{"有効セッション / PIN 不要 /<br/>有効 ?sig= 署名?"}
    Auth -- "いいえ" --> E401["401 Unauthorized"]
    Auth -- "はい" --> Track["端末記録 + スリープ抑止<br/>(署名のみは端末記録なし)"]
    Track --> NextAuth["エンドポイントへ"]
```

1. **LAN 限定チェック**: `LocalNetworkAddresses.IsLocalNetworkAddress(RemoteIpAddress, LocalIpAddress)` で判定します。IPv4-mapped IPv6 は IPv4 に戻して評価し、ループバック、IPv4 プライベート（`10/8`, `172.16/12`, `192.168/16`）・リンクローカル（`169.254/16`）、IPv6 リンクローカル・ULA・サイトローカル・同一 `/64` サブネット（`IPv6SubnetPrefixByteLength = 8`、`IsIPv6Teredo` 除外）を許可します。不一致は認証前に **403 Forbidden** を返します。
2. **DNS Rebinding 対策（Host ヘッダー検証）**: `WebViewerAccessControl.IsAllowedHost` で、任意の IP リテラル（IPv4 / `[IPv6]`）または許可ホスト名（`localhost`、設定 `HostName`、`Environment.MachineName`、`<MachineName>.local`、`Dns.GetHostName()`、`<DnsHostName>.local`）のみ受け入れます。不一致は **PIN 無効時でも 400 Bad Request** を返します。
3. **セキュリティヘッダー付与（`ApplySecurityHeaders`）**:
   - `X-Content-Type-Options: nosniff`
   - `X-Frame-Options: DENY`
   - `Referrer-Policy: no-referrer`
   - `Content-Security-Policy: default-src 'self'; img-src 'self' data: blob:; media-src 'self'; style-src 'self'; script-src 'self'; object-src 'none'; base-uri 'none'; frame-ancestors 'none'; form-action 'self'`
4. **QR コードトークンログイン（`GET /?token=...`）**: すでに有効なセッション Cookie があれば重複セッションを作らず `/` へ 302 リダイレクトします。なければ `TryCreateSessionWithToken` で検証し、成功時に Cookie を発行して `/` へ 302 リダイレクト（URL からトークンを除去）します。
5. **公開パス通過（`WebViewerRoutes.IsPublicPath`）**: 静的アセット 8 パス（`/`, `/app.js`, `/browse.js`, `/gestures.js`, `/playback.js`, `/reader.js`, `/track.js`, `/app.css`）、`/api/strings`、`/api/login` を通します。`/` で有効なセッション Cookie がある場合は Cookie を再送して `MaxAge` を延長（ローリング更新）します。
6. **認証・署名検証**: セッション Cookie（`UseSession`）、`!IsPinRequired`、または `IsSignedItemRequest`（`GET`/`HEAD` のみ、`/api/items/{id}/file`・`/api/items/{id}/hls/index.m3u8`・`/api/items/{id}/hls/{n}.ts` かつ有効な `?sig=`）のいずれかを満たす場合のみ通します。それ以外は **401 Unauthorized** です。非公開要求は `WebViewerActivityMonitor` の計測で囲まれ、セッションまたは PIN 不要経由のみ `WebViewerDeviceTracker.Record(...)` を呼びます。

### 2.2 認証情報・セッション・ブルートフォース対策

- **`WebViewerAccessControl`**（`Security/WebViewerAccessControl.cs`）:
  - 起動ごとに `RandomNumberGenerator` で `AccessToken`（32 バイト Base64Url）、`Pin`（6 桁ゼロ埋め、`PinLength = 6`）、`_signingKey`（32 バイト）をメモリ上に生成します。`Regenerate()` は全再発行＋失敗回数・ロック解除＋全セッション破棄を行います。
  - トークン・PIN・署名比較はすべて `CryptographicOperations.FixedTimeEquals`（文字列長 `<= 256` 制限）を使用します。
  - **PIN 総当たり対策（`VerifyPin`）**: 連続 `MaxFailedAttempts = 5` 回失敗で全端末共通の `LockoutDuration = 1分` ロックアウトとなり、HTTP `429 Too Many Requests` + `Retry-After` を返します（JSON 不正などの 400 は回数に含めません）。
  - **セッション Cookie**: 名前は `mediadeck_session`、`HttpOnly = true`, `SameSite = SameSiteMode.Lax`（QR リダイレクト互換のため）, `Secure = request.IsHttps`（平文 HTTP でもログイン可能にするため HTTPS 時のみ付与）, `Path = "/"`, `IsEssential = true`, `MaxAge = 30日`。
  - **ファイルごとの HMAC 署名**: `HMACSHA256(_signingKey, "item:{mediaItemId}")` の先頭 `SignatureByteLength = 16` バイトを Base64Url 化します。アイテム ID 単位に束縛されますが、`_signingKey` は全端末共通です。
- **`WebViewerSessionStore` / `WebViewerSession`**（`Security/`）:
  - セッション ID 本体ではなく **SHA-256 Base64Url ハッシュ**（`WebViewerSession.Key`）と `DeviceName`・`LastUsedAt` を `<BaseDirectory>/web-viewer-sessions.json` へ `SafeFileUtility.WriteAllTextAtomic` で保存します（設定ファイルと分離し、設定コピーでのセッション漏えいを防止）。
  - 上限 `MaxSessions = 64`（超過時は最古の `LastUsedAt` を破棄）、有効期限 `SessionLifetime = 30日`、保存間引き `SessionSaveInterval = 1時間`（発行・削除・再発行・端末名変更時は即時保存）。
- **追加の API 防御**:
  - `POST /api/items/{id}/playback`: `ReadFromJsonAsync` で `application/json` を必須化し、`ContentLength <= 1024`（超過時 413）、`Position`（`0..1_000_000`）/ `Duration`（`>0..1_000_000`）を検証します。
  - `POST /api/items/{id}/view`: ほかのサイトのフォームから送れないよう、`application/json` 以外を 400 にします。
  - `GET /api/items/{id}/file`: `MediaContentTypes.IsSafeInlineContentType`（`image/svg+xml` を除く `image/*`, `video/*`, `audio/*`, `application/pdf`）以外、または `?download=true` では `Content-Disposition: attachment` で返し、HTML/SVG 等の同一オリジン実行を防ぎます。

### 2.3 端末追跡とスリープ抑止

- **`WebViewerDeviceTracker`**（`Services/WebViewerDeviceTracker.cs`）: ログイン済みは `sessionKey` 単位、PIN 不要時は IP アドレス単位で追跡します。起動時に永続化セッションを復元し、上限 `MaxDevices = 64`（未ログイン端末→最古の順で削除）、UI 通知間引き `UpdateInterval = 30秒`。`Mozilla/` で始まる User-Agent のみ解析し、外部プレイヤー等の UA で既存端末名を上書きしません。
- **`WebViewerActivityMonitor`**（`Services/WebViewerActivityMonitor.cs`）: 処理中リクエストがあり `KeepAwakeWhileViewing` が有効な間、30 秒周期（リクエスト開始時は最小 15 秒間隔）で `SystemSleepUtility.ResetIdleTimer()`（Win32 `SetThreadExecutionState(ES_SYSTEM_REQUIRED)`）を呼びます。

---

## 3. HTTPS と証明書管理

- **`WebViewerCertificateStore`**（`Security/WebViewerCertificateStore.cs`）:
  - 現在のユーザーの Windows 証明書ストア（`StoreName.My`, `StoreLocation.CurrentUser`）を使用します。設定には `CertificateThumbprint` のみ保存し、秘密鍵をファイルや設定に平文保存しません。
  - `Install(X509Certificate2)`: Windows SChannel TLS で利用できるよう、PFX へエクスポートしてから `X509KeyStorageFlags.PersistKeySet | X509KeyStorageFlags.UserKeySet` で取り込み直します。新規追加時のみ `FriendlyName = "MediaDeck Web Viewer"` を付与します。
  - `RemoveIfOwned(thumbprint)`: `FriendlyName == "MediaDeck Web Viewer"` の証明書だけを削除します。`WebViewerService.SelectCertificate` は設定保存成功後に旧証明書を削除し、異常終了時の参照切れを防ぎます。
- **`WebViewerCertificates`**（`Security/WebViewerCertificates.cs`）:
  - **自己署名生成（`CreateSelfSigned`）**: RSA 2048 bit / SHA-256（PKCS#1）。有効期間は `now.AddDays(-1)`～`now.AddDays(825)`（`SelfSignedValidityDays = 825`: iOS の TLS 証明書上限）。`BasicConstraints(CA=false)`, `KeyUsage(DigitalSignature | KeyEncipherment)`, `ServerAuth` EKU, `SubjectKeyIdentifier`, `SubjectAlternativeName`（DNS: 設定 `HostName`・小文字 `MachineName`・`<machine>.local`・`localhost` / IP: IPv4 `HostName`・LAN IPv4・`127.0.0.1`）を付与します。
  - **外部証明書読み込み（`LoadFromFile`）**: 上限 `MaxFileSize = 1 MiB`。PFX/PKCS#12（`.pfx`, `.p12`）および PEM（`.pem`, `.crt`, `.cer` ＋必要に応じ `.key`/`.pem` 秘密鍵ファイル）に対応し、暗号化秘密鍵ならパスワード必須です。エラーは `WebViewerCertificateError`（`FileTooLarge`, `InvalidFileOrPassword`, `NoPrivateKey`, `PasswordRequired`）で返します。
  - **ホスト一致判定（`Covers`）**: SAN のみを照合し（CN 無視）、ワイルドカード（`*.example.com`）は 1 階層のみ一致とみなします。結果は `IsQrCodeHostCoveredByCertificate` として UI 警告に使います。

---

## 4. HTTP API エンドポイント

`WebViewerRoutes.cs` / `WebViewerEndpoints.cs` / `WebViewerApiModels.cs` に定義されています。JSON はすべて `JsonSerializerDefaults.Web`（camelCase）です。

| メソッド・パス | 認証 | 役割・主なパラメータ・キャッシュ |
| --- | --- | --- |
| `GET /` (`?token=...`) | 公開 | `index.html`（`no-cache`, `Vary: Accept-Language`）。サーバーで言語・文言を埋め込み |
| `GET /app.js`, `/browse.js`, `/gestures.js`, `/playback.js`, `/reader.js`, `/track.js`, `/app.css` | 公開 | 埋め込み静的アセット（`no-cache`） |
| `GET /api/strings` | 公開 | `Accept-Language` に応じた画面文言 JSON（`Vary: Accept-Language`） |
| `POST /api/login` | 公開 | `{ pin }`（上限 1024B）。`204` (+Set-Cookie) / `400` / `401` / `413` / `429` (+`Retry-After`) |
| `GET /api/session` | 要認証 | ログイン確認（`204`） |
| `GET /api/items` | 要認証 | 一覧・検索。`q`（空白区切り AND・最大 10 語×100 文字）、`type`（`image\|video\|pdf\|archive`）、`tag`（AND・子孫含む・最大 10）、`folder`、`album`（スマートアルバム対応）、`rate`（`1..5`）、`filter`（`Guid[]` AND）、`sort`（`Guid?`）、`reverse`、`seed`、`skip`、`take`（既定 `60`・上限 `200`）、`maxId`（ページング中のずれ防止）。`IsExists` かつ非 `FolderGroup` のみ対象 |
| `GET /api/suggest` | 要認証 | `?q=`。タグ（名前・読み・ローマ字・別名）とフォルダー（30 秒キャッシュ）を各種別最大 8 件 |
| `GET /api/tags` | 要認証 | 全タグ一覧（`id`, `name`, `parentId`, `count`） |
| `GET /api/folders` | 要認証 | `?path=` 直下フォルダー一覧（単一子フォルダー連続階層の圧縮あり、30 秒キャッシュ） |
| `GET /api/albums` | 要認証 | 全アルバム一覧（`path`, `count`, `isSmart`） |
| `GET /api/filters` | 要認証 | 本体保存済みフィルター一覧（`id`, `name`） |
| `GET /api/sorts` | 要認証 | 本体保存済みソート条件一覧（`id`, `name`、再起動なしで反映）。カスタムプロパティを使う条件は、Web ビューアがまだ対応していないため出さない |
| `GET /api/items/{id}/thumbnail` | 要認証 | `?large=bool`。`image/webp`（以前のバージョンや、WebP を表示できない PC で作ったサムネイルは `image/jpeg`）, `private, max-age=600`, `Last-Modified`（大サイズ未作成時は小サイズへフォールバック） |
| `GET /api/items/{id}/info` | 要認証 | 詳細情報（`folderPath`, `takenTime`, `modifiedTime`, `camera`, `lens`, `rate`, `tags`） |
| `GET /api/items/{id}/playback` | 要認証 | 動画の続き再生位置 `{ position }`（`IVideoResumePositionService` 経由で本体と共有） |
| `POST /api/items/{id}/playback` | 要認証 | `{ position, duration, isSuspended }`（JSON 必須・上限 1024B）。本体と共有し `204` |
| `POST /api/items/{id}/view` | 要認証 | ファイルを開いたことを閲覧履歴に記録（`IMediaViewHistoryService`）。`204` / `400`（JSON 以外）/ `404`。画面は、一覧から開いたファイルはすぐに、めくって表示したファイルは 3 秒表示したあとに送る |
| `GET /api/items/{id}/image` | 要認証 | ブラウザ対応画像（`.jpg/.jpeg/.jfif/.png/.gif/.webp/.bmp/.avif`）は直接配信（Range 対応）、非対応（HEIC/RAW/PSD/TIFF 等）は `BrowserImageConverter` で JPEG 変換配信。`private, no-cache`, `ETag`（更新日時とサイズ）, `Last-Modified` |
| `GET /api/items/{id}/pages` | 要認証 | Archive / PDF のページ数 `{ count }` |
| `GET /api/items/{id}/pages/{number}` | 要認証 | 1 始まりのページ画像（`private, max-age=600`） |
| `GET /api/items/{id}/file` | 認証 / `?sig=` | 元ファイル配信（Range 対応、`?download=true` または非安全 Content-Type は attachment）。`private, no-cache`, `ETag`, `Last-Modified` |
| `GET /api/items/{id}/hls/index.m3u8` | 認証 / `?sig=` | 動画 VOD HLS プレイリスト（`no-cache`、各セグメント URI に `?sig=` を付与） |
| `GET /api/items/{id}/hls/{fileName}` | 認証 / `?sig=` | `{n}.ts` セグメント（`video/mp2t`, `no-cache`, Range 対応）。タイムアウト `503`、失敗 `500`、範囲外 `404` |

---

## 5. メディア変換とページ配信

### 5.1 画像変換（`BrowserImageConverter`）

- Magick.NET（ディスクファイルは `ImageFileReader.Open(sourcePath, MaxLongEdge)`、アーカイブ内バイト列は `ImageFileReader.Read(stream, fileName)`）で読み、`DisplayableJpegConverter`（詳細ビューアのアーカイブ表示と共通）で `AutoOrient()` → 長辺上限 `MaxLongEdge = 4096`（拡大なし）→ 透明な部分を白で塗り CMYK を sRGB へ変換（`ThumbnailImageUtility.NormalizeColorsForJpeg`）→ JPEG 品質 `90` に変換します。
- 同時変換上限は `MaxConcurrentConversions = 2`、同一ファイルの重複要求は 1 回に集約します。待っている要求がすべて取り消された変換は、順番待ちのうちなら取りやめます（続けてめくって通り過ぎた画像で、表示中の画像を待たせないため）。始まった変換は最後まで続けます。
- キャッシュ先: `<TemporaryFolderPath>/web-viewer/{id}-{modifiedTicks:x}-{fileSize:x}.jpg`（`.tmp` 経由の原子的配置、サーバー開始・停止時に全削除）。

### 5.2 HLS オンデマンド変換（`Hls*.cs`）

- **エンコーダー自動選定（`HlsVideoEncoder` / `HlsTranscoder.DetectEncoderAsync`）**: 初回（および `ClearCache()` 後）に 3 フレームの黒映像を実際にエンコードし、次の優先順で選定します。
  1. `h264_nvenc`
  2. `h264_qsv`
  3. `h264_amf`
  4. `libx264`（同梱 GPL 版 FFmpeg によるソフトウェアフォールバック）
  5. `libopenh264`（LGPL 版差し替え時）
  6. `h264_mf`
  - GPU のエンコーダー（`IsHardware`）での変換に失敗した動画（エンコーダーが対応しない大きさなど）は、その動画だけ `libx264` に切り替えます。
- **プレイリスト（`HlsPlaylist`）**: `FFProbe.AnalyseAsync`（タイムアウト 30 秒、取得不可時は DB の `Duration`）から、1 セグメント `SegmentSeconds = 6秒`（末尾端数 `0.1秒` 未満切捨て）の VOD プレイリスト（`#EXT-X-VERSION:3`, `#EXT-X-ENDLIST`）を先行返却します。解析に失敗した結果は覚えず、次の要求で解析し直します。
- **変換引数（`HlsTranscodeArguments`）**:
  - `startSegment > 0` では `-i` の前に `-ss <startSeconds>` を置き高速シーク。
  - 最大解像度 `MaxVideoSize = 1920`（偶数サイズ維持）、`-g`（`clamp(round(max(fps, 5) * 6), 1, 600)`, 不明時 `180`）と `-force_key_frames expr:gte(t,n_forced*6)` でキーフレーム境界を全ジョブ間で一致。
  - `tpad=stop=-1:stop_mode=clone` と `-t <残りの長さ>` で、映像が音声より先に終わる動画でも、プレイリストに書いた最後のセグメントまで書き出す。5 fps 未満の動画は `fps=5` でフレームを増やし、境界に置くフレームがなくならないようにする。
  - 音声は AAC 2ch / 48kHz / 160kbps、`-max_muxing_queue_size 1024`。
  - `-output_ts_offset (startSeconds + TimestampBaseSeconds)`（`TimestampBaseSeconds = 10`）で負 PTS ずれとシーク変換時の不整合を防止。
  - `-hls_flags temp_file+independent_segments` で書き込み完了後のリネームを保証（出力先パスの `%` は `%%` エスケープ）。
- **ジョブ・シーク・並行制御**:
  - 出力先: `<TemporaryFolderPath>/web-viewer-hls/{id}-{modifiedTicks:x}-{fileSize:x}/{jobSeq}/`（ジョブごとに別ディレクトリ）。
  - 同時実行上限 `MaxRunningJobs = 2`。上限到達時の停止優先順は ① `SupersededIdleTimeout (10秒)` 超えの未使用ジョブ → ② 同一動画のジョブ → ③ 最古アクセス。
  - 待機/再起動判定: `RestartDistance = 3` セグメント以内なら `100ms` 間隔で待機（上限 60 秒）、超えていれば新規ジョブ起動（1 要求あたり最大 2 回再起動）。
  - 失敗したジョブの範囲への要求は、失敗から `FailureRetryInterval = 10秒` を過ぎていれば変換し直す（一時的な失敗で、キャッシュがなくなるまで再生できないままにしない）。
  - 複数端末追跡（`HlsRequestedPositions`）: `SamePlaybackDistance = 3` セグメント以内を同一再生カーソルとして扱い、離れた位置の同時視聴を許容。
  - 定期メンテナンス（`MaintenanceInterval = 5秒`）: 最新ジョブ 60 秒 / 旧ジョブ 10 秒無要求で停止、先読み `MaxSegmentsAhead (30)` 超過で停止、`KeepSegmentsBehind (10)` より前のセグメントを削除、10 分無要求の動画キャッシュを削除。
  - 停止時は `Process.Kill(true)` でプロセスツリーごと終了します。

### 5.3 ページリーダー（`WebViewerPageReader`）

- 更新日時とサイズを含むキーで `IWebViewerPageSource` をキャッシュ保持します（上限 `MaxOpenSources = 4`、`IdleTimeout = 30秒`、15 秒間隔回収、参照カウント `UserCount` により読出中の破棄を遅延）。
- `PdfPageSource`: `IPdfPageRenderer.RenderJpegAsync(index, MaxLongEdge = 2400)` で JPEG 描画。
- `ArchivePageSource`: `ArchivePageSession` の `GetPagesAsync`（中身を読まないため、壊れたページがあっても数えられる）でページの一覧を、`ReadPageAsync` でページ画像を読み、ブラウザ対応形式はそのまま、非対応形式は `BrowserImageConverter.ConvertAsync(byte[], fileName)`（キャッシュなし）で JPEG 化します。

---

## 6. フロントエンド（`wwwroot/`）と多言語対応

### 6.1 埋め込み静的アセット

ビルドツールや npm 依存を使わないバニラ ES Modules + CSS です。`MediaDeck.WebViewer.csproj` で `wwwroot\**\*` を `EmbeddedResource` として埋め込み、`WebViewerStaticAssets` が起動時にメモリへ読み込みます。

| ファイル | 役割 |
| --- | --- |
| `wwwroot/index.html` | SPA シェル（`#login`, `#main`, `#browse`, `#viewer`, `#reader`）とサーバー置換プレースホルダー 6 種 |
| `wwwroot/app.js` | メイン制御（セッション確認、URL 同期検索、200ms デバウンス候補検索、無限スクロール `PAGE_SIZE = 60`、3 スライド先読み（失敗した画像は、次に表示するときに読み込み直す）、ネイティブ再生→HLS 自動切替、スライドショー、署名 URL コピー、History API） |
| `wwwroot/browse.js` | フォルダー・タグ・アルバム・フィルター/評価の階層ドリルダウンダイアログ |
| `wwwroot/playback.js` | `trackPlayback`（続き位置取得・再生中 10 秒間隔 / `pause` / `visibilitychange` / スライド破棄時の `keepalive` 報告） |
| `wwwroot/reader.js` | Archive / PDF ページリーダー（左右端タップ・スワイプ・LTR/RTL 切替・進行方向優先先読み・読みかけ保存最大 200 件） |
| `wwwroot/gestures.js` | Pointer Events ベースの横スワイプ・ピンチズーム（最大 8×）・ダブルタップ拡大（2.5×） |
| `wwwroot/track.js` | スライド帯のドラッグ追従と遷移アニメーション（`transitionend` 未発火時 300ms フォールバック） |
| `wwwroot/app.css` | ライト/ダーク追従、`:lang(ja\|zh-Hans\|zh-Hant\|ko)` 書体指定、Safe Area・狭画面・`prefers-reduced-motion` 対応、透明な画像の下に敷く市松模様（一覧の項目の `isTransparent` が `true` の画像に `transparent` クラスを付ける。JPEG へ変換して配信する画像は透明な部分が白くなるため、模様は見えない） |

`localStorage` の主なキー: `mediadeck.webviewer.sort`, `mediadeck.webviewer.slideshow`, `mediadeck.webviewer.reader.direction.<mediaType>`, `mediadeck.webviewer.reader.pages`。

### 6.2 多言語対応

`Accept-Language` に応じた言語ネゴシエーション（`WebViewerLanguageNegotiator`）、HTML への文言埋め込み（`WebViewerLocalizedStrings`）、および `WebViewerWeb_` キー解決（`WebViewerWebStrings`）の運用ルールは [localization.md](localization.md#web-ビューア) を参照してください。

---

## 7. 注意点・制約とテスト

1. **平文 HTTP 時の制約**: Cookie に `Secure` を付けないためログインはできますが、Secure Context 制約で Screen Wake Lock と Clipboard API が無効になります（URL コピーは手動選択欄へフォールバック）。
2. **リバースプロキシ・独自ドメイン時の Host 制限**: DNS Rebinding 対策により、IP リテラル・`localhost`・PC 名・設定 `HostName` 以外の `Host` ヘッダーは PIN 不要時も 400 で拒否されるため、`HostName` の設定が必須です。
3. **端末切断と `?sig=` 署名 URL の寿命差**: `DisconnectDevice` はセッションを即時無効化しますが、外部プレイヤー用の `?sig=` URL は共通 `_signingKey` を使うため `RegenerateCredentials()` またはアプリ再起動まで有効です。
4. **HLS のブラウザ互換性**: フロントエンドに `hls.js` は同梱せず、`<video>` のネイティブ HLS 再生（`canPlayType('application/vnd.apple.mpegurl')`）に依存します。非対応ブラウザではダウンロード／外部プレイヤー URL コピーへ誘導します。
5. **FFmpeg GPL 版依存**: GPU エンコーダー非搭載環境でのソフトウェア変換は `libx264` を前提としています。
6. **UI スレッド上のコレクション参照**: `ITagsManager.Tags` や `SearchDefinitionsConfigModel` のコレクションは UI スレッドで変更され得るため、各リポジトリ／カタログは `.ToArray()` でスナップショットを取ってから読みます。
7. **ファイル・文言追加時の必須更新**: `wwwroot/` にファイルを追加したときは `WebViewerStaticAssets.AssetDefinitions` に追記します。文言追加時は `WebViewerWebStrings.Names` / `PluralNames` と全 11 言語の `MediaDeck/Strings/*/Resources.resw` を同期更新します（`RepositoryConsistencyTests` が検出）。

- **テスト**: `MediaDeck.Core.Tests/WebViewer/` に計 19 テストファイル（結合テスト `WebViewerServerTests`、アクセス制御、セッション永続化、端末追跡、証明書、HLS 変換・並行制御、リポジトリ、ページリーダー、ローカライズ）。

---

## 8. 関連ファイル一覧

| 分類 | パス |
| --- | --- |
| 公開契約・設定 | `MediaDeck.Composition/Interfaces/Services/IWebViewerService.cs`、`MediaDeck.Composition/Stores/Config/Model/WebViewerConfigModel.cs` |
| サービス本体・監視 | `MediaDeck.WebViewer/Services/WebViewerService.cs`、`WebViewerDeviceTracker.cs`、`WebViewerActivityMonitor.cs` |
| サーバー・ミドルウェア・API | `MediaDeck.WebViewer/Server/*` |
| セキュリティ・証明書 | `MediaDeck.WebViewer/Security/*` |
| ネットワーク・QR | `MediaDeck.WebViewer/Network/LocalNetworkAddresses.cs`、`MediaDeck.WebViewer/Qr/QrCodeImageGenerator.cs` |
| メディア処理・リポジトリ | `MediaDeck.WebViewer/Media/*` |
| ローカライズ | `MediaDeck.WebViewer/Localization/*` |
| フロントエンド | `MediaDeck.WebViewer/wwwroot/*` |
| テスト | `MediaDeck.Core.Tests/WebViewer/*` |
