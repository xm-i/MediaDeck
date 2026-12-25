using System.Text.Json;
using MediaDeck.Common.Utilities;
using Microsoft.Extensions.Logging;

namespace MediaDeck.WebViewer.Security;

/// <summary>
/// ログイン済みの端末をファイルに保存し、アプリを再起動してもログインを保てるようにするストア
/// </summary>
/// <remarks>
/// セッション ID そのものは保存せず、元に戻せないハッシュだけを保存します。
/// 設定を別の PC へコピーしてもログインまで引き継がれないよう、設定ファイルとは別のファイルにします。
/// </remarks>
internal sealed class WebViewerSessionStore {
	/// <summary>
	/// 保存先のファイル名（アプリのデータフォルダーに置く）
	/// </summary>
	public const string FileName = "web-viewer-sessions.json";

	private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

	private readonly string _filePath;
	private readonly ILogger _logger;

	/// <summary>
	/// <see cref="WebViewerSessionStore"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="directory">保存先のフォルダー</param>
	/// <param name="logger">ロガー</param>
	public WebViewerSessionStore(string directory, ILogger logger) {
		this._filePath = Path.Combine(directory, FileName);
		this._logger = logger;
	}

	/// <summary>
	/// 保存したセッションを読み込みます。
	/// </summary>
	/// <returns>セッションの一覧。ファイルがない場合や読めない場合は空（端末はログインし直しになる）</returns>
	public IReadOnlyList<WebViewerSession> Load() {
		if (!File.Exists(this._filePath)) {
			return [];
		}
		try {
			var sessions = JsonSerializer.Deserialize<List<WebViewerSession?>>(File.ReadAllText(this._filePath), JsonOptions) ?? [];
			return [.. sessions.OfType<WebViewerSession>().Where(x => !string.IsNullOrEmpty(x.Key))];
		} catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException) {
			this._logger.LogWarning(ex, "Web ビューアのログイン情報を読み込めませんでした。");
			return [];
		}
	}

	/// <summary>
	/// セッションの一覧を保存します。失敗しても、アプリを終了するまではログインを保てるため例外は送出しません。
	/// </summary>
	/// <param name="sessions">セッションの一覧</param>
	public void Save(IReadOnlyCollection<WebViewerSession> sessions) {
		try {
			SafeFileUtility.WriteAllTextAtomic(this._filePath, JsonSerializer.Serialize(sessions, JsonOptions));
		} catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) {
			this._logger.LogWarning(ex, "Web ビューアのログイン情報を保存できませんでした。");
		}
	}
}