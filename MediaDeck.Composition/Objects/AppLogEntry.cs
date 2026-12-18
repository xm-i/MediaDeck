using MediaDeck.Composition.Enum;

namespace MediaDeck.Composition.Objects;

/// <summary>
/// アプリ内ログバッファに保持する 1 件分のログ
/// </summary>
public record AppLogEntry {
	/// <summary>
	/// バッファへ追加された順の通し番号。バッファが割り当てるため、追加前の値は使われない。
	/// </summary>
	public long Sequence {
		get;
		init;
	}

	/// <summary>
	/// ログの発生日時
	/// </summary>
	public required DateTimeOffset Timestamp {
		get;
		init;
	}

	/// <summary>
	/// ログレベル
	/// </summary>
	public required AppLogLevel Level {
		get;
		init;
	}

	/// <summary>
	/// 発生源（ロガーのカテゴリ名）。不明な場合は <c>null</c>
	/// </summary>
	public string? Category {
		get;
		init;
	}

	/// <summary>
	/// ログメッセージ
	/// </summary>
	public required string Message {
		get;
		init;
	}

	/// <summary>
	/// 出力したスレッドの ID。不明な場合は <c>null</c>
	/// </summary>
	public int? ThreadId {
		get;
		init;
	}

	/// <summary>
	/// 例外の型名。例外がない場合は <c>null</c>
	/// </summary>
	public string? ExceptionType {
		get;
		init;
	}

	/// <summary>
	/// 例外の詳細（型・メッセージ・スタックトレース・内部例外を含む全文）。例外がない場合は <c>null</c>
	/// </summary>
	public string? ExceptionDetail {
		get;
		init;
	}

	/// <summary>
	/// 例外を伴うログかどうか
	/// </summary>
	public bool HasException {
		get {
			return !string.IsNullOrEmpty(this.ExceptionDetail);
		}
	}

	/// <summary>
	/// 一覧表示用の時刻文字列（例: 14:03:21.045）
	/// </summary>
	public string TimeText {
		get {
			return this.Timestamp.ToLocalTime().ToString("HH:mm:ss.fff", System.Globalization.CultureInfo.InvariantCulture);
		}
	}

	/// <summary>
	/// 一覧表示用の短いレベル表記（例: EROR）
	/// </summary>
	public string LevelText {
		get {
			return ToShortLevelText(this.Level);
		}
	}

	/// <summary>
	/// 一覧表示用の 1 行メッセージ。例外がある場合は例外の型名を末尾に添える。
	/// </summary>
	public string SummaryText {
		get {
			var firstLine = GetFirstLine(this.Message);
			return string.IsNullOrEmpty(this.ExceptionType) ? firstLine : $"{firstLine}  [{this.ExceptionType}]";
		}
	}

	/// <summary>
	/// ログレベルをログファイルと同じ 4 文字の表記に変換します。
	/// </summary>
	/// <param name="level">ログレベル</param>
	/// <returns>4 文字のレベル表記</returns>
	public static string ToShortLevelText(AppLogLevel level) {
		return level switch {
			AppLogLevel.Verbose => "VERB",
			AppLogLevel.Debug => "DBUG",
			AppLogLevel.Information => "INFO",
			AppLogLevel.Warning => "WARN",
			AppLogLevel.Error => "EROR",
			AppLogLevel.Fatal => "FATL",
			_ => "????"
		};
	}

	/// <summary>
	/// 複数行のテキストから最初の行を取り出します。
	/// </summary>
	/// <param name="text">対象のテキスト</param>
	/// <returns>最初の行</returns>
	private static string GetFirstLine(string text) {
		var index = text.IndexOfAny(['\r', '\n']);
		return index < 0 ? text : text[..index];
	}
}