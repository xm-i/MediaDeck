using System.Net;
using MediaDeck.Composition.Objects;

namespace MediaDeck.WebViewer.Services;

/// <summary>
/// Web ビューアで閲覧した端末の一覧を記録するクラス
/// </summary>
/// <remarks>
/// ログインした端末はセッションごと、PIN なしで閲覧した端末は IP アドレスごとに 1 台として数えます。
/// </remarks>
internal sealed class WebViewerDeviceTracker : IDisposable {
	/// <summary>
	/// 記録する端末の数の上限。超えた場合は、最後のアクセスが古いものから除く
	/// </summary>
	public const int MaxDevices = 30;

	/// <summary>
	/// 最後にアクセスした日時を更新する間隔。画像 1 枚ごとの要求で一覧を作り直さないようにする
	/// </summary>
	public static readonly TimeSpan UpdateInterval = TimeSpan.FromSeconds(30);

	/// <summary>
	/// User-Agent に含まれる文字列と端末の種類の対応（先に一致したものを使う）
	/// </summary>
	private static readonly (string Token, string Name)[] Platforms = [
		("iPhone", "iPhone"),
		("iPad", "iPad"),
		("Android", "Android"),
		("Windows", "Windows"),
		("Macintosh", "Mac"),
		("CrOS", "ChromeOS"),
		("Linux", "Linux"),
	];

	/// <summary>
	/// User-Agent に含まれる文字列とブラウザーの対応（先に一致したものを使う。Edge などは Chrome や Safari の文字列も含むため先に調べる）
	/// </summary>
	private static readonly (string Token, string Name)[] Browsers = [
		("Edg", "Edge"),
		("SamsungBrowser/", "Samsung Internet"),
		("FxiOS/", "Firefox"),
		("Firefox/", "Firefox"),
		("CriOS/", "Chrome"),
		("Chrome/", "Chrome"),
		("Safari/", "Safari"),
	];

	private readonly TimeProvider _timeProvider;
	private readonly Lock _lock = new();
	private readonly Dictionary<string, Entry> _entries = new(StringComparer.Ordinal);
	private readonly ReactiveProperty<IReadOnlyList<WebViewerDevice>> _devices = new([]);
	private bool _isPinRequired;

	/// <summary>
	/// <see cref="WebViewerDeviceTracker"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="timeProvider">時刻の取得元</param>
	public WebViewerDeviceTracker(TimeProvider timeProvider) {
		this._timeProvider = timeProvider;
	}

	/// <summary>
	/// 閲覧した端末の一覧（最後のアクセスが新しい順）
	/// </summary>
	public ReadOnlyReactiveProperty<IReadOnlyList<WebViewerDevice>> Devices {
		get {
			return this._devices;
		}
	}

	/// <summary>
	/// PIN を必須にしているかどうかを設定します。必須にしていない間は、どの端末も切断できないものとして扱います。
	/// </summary>
	/// <param name="isPinRequired">PIN を必須にしているかどうか</param>
	public void SetPinRequired(bool isPinRequired) {
		lock (this._lock) {
			this._isPinRequired = isPinRequired;
			this.Publish();
		}
	}

	/// <summary>
	/// 端末からのアクセスを記録します。
	/// </summary>
	/// <param name="sessionId">有効なセッション ID。ログインしていない場合は <c>null</c></param>
	/// <param name="address">端末の IP アドレス</param>
	/// <param name="userAgent">User-Agent ヘッダーの値</param>
	public void Record(string? sessionId, IPAddress? address, string? userAgent) {
		var addressText = (address is { IsIPv4MappedToIPv6: true } ? address.MapToIPv4() : address)?.ToString() ?? string.Empty;
		var now = this._timeProvider.GetUtcNow();
		lock (this._lock) {
			var key = sessionId ?? addressText;
			var isNew = !this._entries.TryGetValue(key, out var entry);
			if (entry == null) {
				entry = new Entry { SessionId = sessionId };
				this._entries.Add(key, entry);
			}
			// 動画の再生では、ブラウザーではなく OS のプレイヤーの名前で届くことがあるため、名前が分かる場合だけ置き換える
			var name = CreateDeviceName(userAgent) is { Length: > 0 } knownName ? knownName : entry.Name;
			if (!isNew && entry.Name == name && entry.Address == addressText && now - entry.LastAccessedAt < UpdateInterval) {
				return;
			}
			entry.Name = name;
			entry.Address = addressText;
			entry.LastAccessedAt = now;
			if (this._entries.Count > MaxDevices) {
				this._entries.Remove(this._entries.MinBy(x => x.Value.LastAccessedAt).Key);
			}
			this.Publish();
		}
	}

	/// <summary>
	/// 端末を一覧から除きます。
	/// </summary>
	/// <param name="id">端末の ID</param>
	/// <returns>端末のセッション ID。見つからない場合やログインしていない場合は <c>null</c></returns>
	public string? Remove(Guid id) {
		lock (this._lock) {
			if (this._entries.FirstOrDefault(x => x.Value.Id == id) is not { Key: { } key, Value: { } entry }) {
				return null;
			}
			this._entries.Remove(key);
			this.Publish();
			return entry.SessionId;
		}
	}

	/// <summary>
	/// 記録した端末をすべて消します。
	/// </summary>
	public void Clear() {
		lock (this._lock) {
			this._entries.Clear();
			this.Publish();
		}
	}

	/// <inheritdoc />
	public void Dispose() {
		this._devices.Dispose();
	}

	/// <summary>
	/// User-Agent から、端末とブラウザーの種類を表す名前を作ります。
	/// </summary>
	/// <param name="userAgent">User-Agent ヘッダーの値</param>
	/// <returns>名前。ブラウザー以外からの場合や、種類が分からない場合は空文字</returns>
	internal static string CreateDeviceName(string? userAgent) {
		if (userAgent == null || !userAgent.StartsWith("Mozilla/", StringComparison.Ordinal)) {
			return string.Empty;
		}
		return string.Join(" · ", new[] { FindName(Platforms, userAgent), FindName(Browsers, userAgent) }.OfType<string>());
	}

	/// <summary>
	/// User-Agent に含まれる文字列に対応する名前を探します。
	/// </summary>
	/// <param name="names">文字列と名前の対応</param>
	/// <param name="userAgent">User-Agent ヘッダーの値</param>
	/// <returns>名前。見つからない場合は <c>null</c></returns>
	private static string? FindName((string Token, string Name)[] names, string userAgent) {
		return names.FirstOrDefault(x => userAgent.Contains(x.Token, StringComparison.Ordinal)).Name;
	}

	/// <summary>
	/// 一覧を作り直して通知します。ロックを取得した状態で呼び出します。
	/// </summary>
	private void Publish() {
		this._devices.Value = [.. this._entries.Values
			.OrderByDescending(x => x.LastAccessedAt)
			.Select(x => new WebViewerDevice(x.Id, x.Name, x.Address, x.LastAccessedAt, this._isPinRequired && x.SessionId != null))];
	}

	/// <summary>
	/// 記録した端末 1 台の情報
	/// </summary>
	private sealed class Entry {
		/// <summary>
		/// 端末を区別する ID
		/// </summary>
		public Guid Id {
			get;
		} = Guid.NewGuid();

		/// <summary>
		/// セッション ID。ログインしていない場合は <c>null</c>
		/// </summary>
		public string? SessionId {
			get;
			init;
		}

		/// <summary>
		/// 端末とブラウザーの種類
		/// </summary>
		public string Name {
			get;
			set;
		} = string.Empty;

		/// <summary>
		/// IP アドレス
		/// </summary>
		public string Address {
			get;
			set;
		} = string.Empty;

		/// <summary>
		/// 最後にアクセスした日時
		/// </summary>
		public DateTimeOffset LastAccessedAt {
			get;
			set;
		}
	}
}