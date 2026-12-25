using System.Buffers.Text;
using System.Globalization;
using System.Net;
using System.Security.Cryptography;
using System.Text;

namespace MediaDeck.WebViewer.Security;

/// <summary>
/// LAN 内 Web ビューアへの簡易アクセス制御。
/// </summary>
/// <remarks>
/// <para>QR コードの URL に含めるアクセストークン、または設定画面に表示する PIN を照合できた端末にセッションを発行します。
/// トークンと PIN はメモリ上にだけ保持し、<see cref="Regenerate"/> またはアプリの再起動で無効になります。
/// セッションはハッシュだけを <see cref="WebViewerSessionStore"/> に保存し、<see cref="Regenerate"/> か <see cref="RemoveSession"/> で破棄するか、
/// 最後に使ってから <see cref="SessionLifetime"/> が過ぎるまで有効です。</para>
/// <para>PIN の総当たりを防ぐため、照合の失敗が続いた場合は一定時間すべての端末からの照合を受け付けません。</para>
/// <para>外部プレイヤー（VLC 等）はブラウザの Cookie を持たないため、ファイルごとの署名を付けた URL でも配信を許可します。</para>
/// <para>DNS rebinding（外部のドメイン名を後から LAN 内のアドレスへ向け直し、ブラウザに同じサイトとして読ませる攻撃）を防ぐため、
/// 要求の Host が IP アドレスか <see cref="SetAllowedHostNames"/> で設定した名前の場合だけ受け付けます。</para>
/// </remarks>
internal sealed class WebViewerAccessControl {
	/// <summary>
	/// セッション ID を保持する Cookie の名前
	/// </summary>
	public const string SessionCookieName = "mediadeck_session";

	/// <summary>
	/// PIN の桁数
	/// </summary>
	public const int PinLength = 6;

	/// <summary>
	/// PIN の値の上限（この値は含まない）。<see cref="PinLength"/> 桁で表せる数
	/// </summary>
	private const int PinUpperBound = 1_000_000;

	/// <summary>
	/// PIN を <see cref="PinLength"/> 桁のゼロ埋めで表す書式
	/// </summary>
	private const string PinFormat = "D6";

	/// <summary>
	/// 照合の受け付けを止めるまでに許す、連続した失敗の回数
	/// </summary>
	public const int MaxFailedAttempts = 5;

	/// <summary>
	/// 失敗が続いた場合に照合を受け付けない時間
	/// </summary>
	public static readonly TimeSpan LockoutDuration = TimeSpan.FromMinutes(1);

	/// <summary>
	/// 同時に保持するセッション数の上限。超えた場合は、最後に使った日時が古いものから破棄する
	/// </summary>
	public const int MaxSessions = 64;

	/// <summary>
	/// 最後に使ってからセッションが無効になるまでの時間
	/// </summary>
	public static readonly TimeSpan SessionLifetime = TimeSpan.FromDays(30);

	/// <summary>
	/// セッションを最後に使った日時を保存し直す間隔。要求のたびに保存しないようにする
	/// </summary>
	private static readonly TimeSpan SessionSaveInterval = TimeSpan.FromHours(1);

	/// <summary>
	/// アクセストークン・セッション ID・署名鍵の乱数のバイト数
	/// </summary>
	private const int SecretByteLength = 32;

	/// <summary>
	/// ファイルごとの署名に使うバイト数（HMAC-SHA256 の先頭部分）
	/// </summary>
	private const int SignatureByteLength = 16;

	private readonly TimeProvider _timeProvider;
	private readonly WebViewerSessionStore? _sessionStore;
	private readonly Lock _lock = new();

	/// <summary>
	/// 発行済みのセッション。キーはセッション ID のハッシュ
	/// </summary>
	private readonly Dictionary<string, WebViewerSession> _sessions = new(StringComparer.Ordinal);

	/// <summary>
	/// セッションを最後に保存した日時
	/// </summary>
	private DateTimeOffset _sessionsSavedAt;

	private byte[] _accessToken = [];
	private byte[] _pin = [];
	private byte[] _signingKey = [];
	private int _failedAttempts;
	private DateTimeOffset? _lockedUntil;
	private bool _isPinRequired = true;

	/// <summary>
	/// 受け付ける Host の名前（IP アドレス以外）。小文字・末尾のドットなしで保持する
	/// </summary>
	private HashSet<string> _allowedHostNames = new(StringComparer.OrdinalIgnoreCase) { "localhost" };

	/// <summary>
	/// <see cref="WebViewerAccessControl"/> クラスの新しいインスタンスを初期化し、アクセストークンと PIN を生成して、保存したセッションを読み込みます。
	/// </summary>
	/// <param name="timeProvider">現在時刻の取得に使う <see cref="TimeProvider"/>。省略時はシステム時刻</param>
	/// <param name="sessionStore">セッションの保存先。省略時は保存しない</param>
	public WebViewerAccessControl(TimeProvider? timeProvider = null, WebViewerSessionStore? sessionStore = null) {
		this._timeProvider = timeProvider ?? TimeProvider.System;
		this._sessionStore = sessionStore;
		this.CreateCredentials();
		this._sessionsSavedAt = this._timeProvider.GetUtcNow();
		foreach (var session in sessionStore?.Load() ?? []) {
			if (!this.IsExpired(session)) {
				this._sessions[session.Key] = session;
			}
		}
	}

	/// <summary>
	/// QR コードの URL に含めるアクセストークン
	/// </summary>
	public string AccessToken {
		get {
			lock (this._lock) {
				return Encoding.ASCII.GetString(this._accessToken);
			}
		}
	}

	/// <summary>
	/// 閲覧に PIN（または QR コードによるログイン）を必須にするかどうか。無効の場合は LAN 内の端末から認証なしで閲覧できる
	/// </summary>
	public bool IsPinRequired {
		get {
			return Volatile.Read(ref this._isPinRequired);
		}
		set {
			Volatile.Write(ref this._isPinRequired, value);
		}
	}

	/// <summary>
	/// 受け付ける Host の名前（ドメイン名）を設定します。IP アドレスの Host は設定にかかわらず受け付けます。
	/// </summary>
	/// <remarks>
	/// HTTPS の自己署名証明書と同じく、設定したドメイン名・PC 名・<c>PC 名.local</c>・<c>localhost</c> を渡します。
	/// </remarks>
	/// <param name="hostNames">受け付ける名前</param>
	public void SetAllowedHostNames(IEnumerable<string> hostNames) {
		var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "localhost" };
		foreach (var hostName in hostNames) {
			var normalized = NormalizeHostName(hostName);
			if (normalized.Length > 0) {
				names.Add(normalized);
			}
		}
		Volatile.Write(ref this._allowedHostNames, names);
	}

	/// <summary>
	/// 要求の Host を受け付けるかどうかを判定します。
	/// </summary>
	/// <remarks>
	/// DNS rebinding は攻撃者のドメイン名を使うため、IP アドレスの Host は受け付け、名前の場合は設定した名前だけを受け付けます。
	/// </remarks>
	/// <param name="host">要求の Host（ポート番号を除いたもの。IPv6 アドレスは角かっこ付きでもよい）</param>
	/// <returns>受け付ける場合は true</returns>
	public bool IsAllowedHost(string? host) {
		if (string.IsNullOrWhiteSpace(host)) {
			return false;
		}
		var trimmed = host.Trim();
		var addressText = trimmed.StartsWith('[') && trimmed.EndsWith(']') ? trimmed[1..^1] : trimmed;
		if (IPAddress.TryParse(addressText, out _)) {
			return true;
		}
		var normalized = NormalizeHostName(trimmed);
		return normalized.Length > 0 && Volatile.Read(ref this._allowedHostNames).Contains(normalized);
	}

	/// <summary>
	/// 手入力で接続する場合の PIN
	/// </summary>
	public string Pin {
		get {
			lock (this._lock) {
				return Encoding.ASCII.GetString(this._pin);
			}
		}
	}

	/// <summary>
	/// アクセストークン・PIN・署名鍵を作り直し、発行済みのセッションと照合の失敗回数をすべて破棄します。
	/// </summary>
	public void Regenerate() {
		lock (this._lock) {
			this.CreateCredentials();
			this._failedAttempts = 0;
			this._lockedUntil = null;
			this._sessions.Clear();
			this.SaveSessions();
		}
	}

	/// <summary>
	/// アクセストークン・PIN・署名鍵を作ります。初期化中か、ロックを取得した状態で呼び出します。
	/// </summary>
	private void CreateCredentials() {
		this._accessToken = Encoding.ASCII.GetBytes(CreateRandomString());
		this._pin = Encoding.ASCII.GetBytes(RandomNumberGenerator.GetInt32(0, PinUpperBound).ToString(PinFormat, CultureInfo.InvariantCulture));
		this._signingKey = RandomNumberGenerator.GetBytes(SecretByteLength);
	}

	/// <summary>
	/// アクセストークンを照合し、一致した場合はセッションを発行します。
	/// </summary>
	/// <param name="token">照合するアクセストークン</param>
	/// <param name="sessionId">発行したセッション ID。一致しなかった場合は <c>null</c></param>
	/// <returns>一致した場合は true</returns>
	public bool TryCreateSessionWithToken(string? token, out string? sessionId) {
		lock (this._lock) {
			if (!FixedTimeEquals(this._accessToken, token)) {
				sessionId = null;
				return false;
			}
			sessionId = this.CreateSessionCore();
			return true;
		}
	}

	/// <summary>
	/// PIN を照合し、一致した場合はセッションを発行します。
	/// </summary>
	/// <param name="pin">照合する PIN</param>
	/// <returns>照合結果</returns>
	public PinVerificationResult VerifyPin(string? pin) {
		lock (this._lock) {
			var now = this._timeProvider.GetUtcNow();
			if (this._lockedUntil is { } lockedUntil) {
				if (now < lockedUntil) {
					return PinVerificationResult.LockedOut(lockedUntil - now);
				}
				this._lockedUntil = null;
			}

			if (FixedTimeEquals(this._pin, pin?.Trim())) {
				this._failedAttempts = 0;
				return PinVerificationResult.Success(this.CreateSessionCore());
			}

			this._failedAttempts++;
			if (this._failedAttempts >= MaxFailedAttempts) {
				this._failedAttempts = 0;
				this._lockedUntil = now + LockoutDuration;
			}
			return PinVerificationResult.Invalid();
		}
	}

	/// <summary>
	/// 発行済みのセッションかどうかを判定します。
	/// </summary>
	/// <param name="sessionId">セッション ID</param>
	/// <returns>有効なセッションであれば true</returns>
	public bool IsValidSession(string? sessionId) {
		if (string.IsNullOrEmpty(sessionId)) {
			return false;
		}
		lock (this._lock) {
			return this._sessions.TryGetValue(CreateSessionKey(sessionId), out var session) && !this.IsExpired(session);
		}
	}

	/// <summary>
	/// 端末が送ってきたセッション ID を照合し、有効であれば最後に使った日時を更新します。
	/// </summary>
	/// <param name="sessionId">セッション ID</param>
	/// <param name="deviceName">端末とブラウザーの種類。分からない場合は空文字（記録済みの名前を変えない）</param>
	/// <returns>セッションのキー（<see cref="WebViewerSession.Key"/>）。有効なセッションでない場合は <c>null</c></returns>
	public string? UseSession(string? sessionId, string deviceName) {
		if (string.IsNullOrEmpty(sessionId)) {
			return null;
		}
		var key = CreateSessionKey(sessionId);
		lock (this._lock) {
			if (!this._sessions.TryGetValue(key, out var session) || this.IsExpired(session)) {
				return null;
			}
			var now = this._timeProvider.GetUtcNow();
			var isRenamed = deviceName.Length > 0 && deviceName != session.DeviceName;
			this._sessions[key] = session with {
				DeviceName = isRenamed ? deviceName : session.DeviceName,
				LastUsedAt = now
			};
			if (isRenamed || now - this._sessionsSavedAt >= SessionSaveInterval) {
				this.SaveSessions();
			}
			return key;
		}
	}

	/// <summary>
	/// 有効なセッションの一覧を取得します。
	/// </summary>
	/// <returns>セッションの一覧</returns>
	public IReadOnlyList<WebViewerSession> GetSessions() {
		lock (this._lock) {
			return [.. this._sessions.Values.Where(x => !this.IsExpired(x))];
		}
	}

	/// <summary>
	/// セッションを破棄します。破棄した端末は、もう一度 PIN か QR コードでログインするまで閲覧できません。
	/// </summary>
	/// <remarks>
	/// 外部プレイヤーへ渡した署名付きの URL は、すべての端末で共通の鍵を使うため、<see cref="Regenerate"/> まで無効になりません。
	/// </remarks>
	/// <param name="sessionKey">セッションのキー（<see cref="WebViewerSession.Key"/>）</param>
	public void RemoveSession(string sessionKey) {
		lock (this._lock) {
			if (this._sessions.Remove(sessionKey)) {
				this.SaveSessions();
			}
		}
	}

	/// <summary>
	/// 外部プレイヤーへ渡す URL に付ける、ファイルごとの署名を作成します。
	/// </summary>
	/// <param name="mediaItemId">メディアアイテム ID</param>
	/// <returns>署名（URL にそのまま含められる文字列）</returns>
	public string CreateItemSignature(long mediaItemId) {
		lock (this._lock) {
			return Base64Url.EncodeToString(this.ComputeItemSignature(mediaItemId));
		}
	}

	/// <summary>
	/// ファイルごとの署名を照合します。
	/// </summary>
	/// <param name="mediaItemId">メディアアイテム ID</param>
	/// <param name="signature">照合する署名</param>
	/// <returns>一致した場合は true</returns>
	public bool IsValidItemSignature(long mediaItemId, string? signature) {
		if (string.IsNullOrEmpty(signature)) {
			return false;
		}
		byte[] actual;
		try {
			actual = Base64Url.DecodeFromChars(signature);
		} catch (FormatException) {
			return false;
		}
		lock (this._lock) {
			return CryptographicOperations.FixedTimeEquals(this.ComputeItemSignature(mediaItemId), actual);
		}
	}

	/// <summary>
	/// ファイルごとの署名を計算します。ロックを取得した状態で呼び出します。
	/// </summary>
	/// <param name="mediaItemId">メディアアイテム ID</param>
	/// <returns>署名のバイト列</returns>
	private byte[] ComputeItemSignature(long mediaItemId) {
		var message = Encoding.ASCII.GetBytes(string.Create(CultureInfo.InvariantCulture, $"item:{mediaItemId}"));
		return HMACSHA256.HashData(this._signingKey, message)[..SignatureByteLength];
	}

	/// <summary>
	/// セッションを発行します。上限を超えた場合は古いセッションを破棄します。ロックを取得した状態で呼び出します。
	/// </summary>
	/// <returns>発行したセッション ID</returns>
	private string CreateSessionCore() {
		var sessionId = CreateRandomString();
		var key = CreateSessionKey(sessionId);
		if (this._sessions.Count >= MaxSessions) {
			this._sessions.Remove(this._sessions.Values.MinBy(x => x.LastUsedAt)!.Key);
		}
		this._sessions[key] = new WebViewerSession(key, string.Empty, this._timeProvider.GetUtcNow());
		this.SaveSessions();
		return sessionId;
	}

	/// <summary>
	/// 期限の切れたセッションを除いて保存します。ロックを取得した状態で呼び出します。
	/// </summary>
	private void SaveSessions() {
		foreach (var expired in this._sessions.Values.Where(this.IsExpired).ToArray()) {
			this._sessions.Remove(expired.Key);
		}
		this._sessionsSavedAt = this._timeProvider.GetUtcNow();
		this._sessionStore?.Save(this._sessions.Values);
	}

	/// <summary>
	/// セッションの期限が切れているかどうかを判定します。
	/// </summary>
	/// <param name="session">セッション</param>
	/// <returns>切れている場合は true</returns>
	private bool IsExpired(WebViewerSession session) {
		return this._timeProvider.GetUtcNow() - session.LastUsedAt >= SessionLifetime;
	}

	/// <summary>
	/// セッション ID から、保存や照合に使うハッシュを作ります。
	/// </summary>
	/// <param name="sessionId">セッション ID</param>
	/// <returns>ハッシュ</returns>
	private static string CreateSessionKey(string sessionId) {
		return Base64Url.EncodeToString(SHA256.HashData(Encoding.UTF8.GetBytes(sessionId)));
	}

	/// <summary>
	/// URL や Cookie にそのまま含められる、推測困難なランダム文字列を生成します。
	/// </summary>
	/// <returns>ランダム文字列</returns>
	private static string CreateRandomString() {
		return Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(SecretByteLength));
	}

	/// <summary>
	/// Host の名前を比較用に整えます（前後の空白と末尾のドットを除き、小文字にする）。
	/// </summary>
	/// <param name="hostName">Host の名前</param>
	/// <returns>整えた名前。空の場合は空文字</returns>
	private static string NormalizeHostName(string? hostName) {
		return string.IsNullOrWhiteSpace(hostName) ? string.Empty : hostName.Trim().TrimEnd('.').ToLowerInvariant();
	}

	/// <summary>
	/// 保持している秘密値と入力値を、処理時間から一致した長さを推測されないよう比較します。
	/// </summary>
	/// <param name="expected">保持している秘密値</param>
	/// <param name="actual">入力値</param>
	/// <returns>一致した場合は true</returns>
	private static bool FixedTimeEquals(byte[] expected, string? actual) {
		if (string.IsNullOrEmpty(actual) || actual.Length > 256) {
			return false;
		}
		return CryptographicOperations.FixedTimeEquals(expected, Encoding.UTF8.GetBytes(actual));
	}
}