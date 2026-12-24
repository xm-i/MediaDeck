using System.Globalization;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Objects;
using Serilog.Core;
using Serilog.Events;

namespace MediaDeck.Core.Services.Logging;

/// <summary>
/// Serilog のログイベントを <see cref="IAppLogBuffer"/> へ書き込むシンク
/// </summary>
/// <param name="buffer">書き込み先のログバッファ</param>
public class AppLogBufferSink(IAppLogBuffer buffer) : ILogEventSink {
	/// <summary>
	/// ロガーのカテゴリ名を保持するプロパティ名
	/// </summary>
	private const string SourceContextPropertyName = "SourceContext";

	/// <summary>
	/// スレッド ID を保持するプロパティ名（Serilog.Enrichers.Thread が付与する）
	/// </summary>
	private const string ThreadIdPropertyName = "ThreadId";

	private readonly IAppLogBuffer _buffer = buffer;

	/// <inheritdoc />
	public void Emit(LogEvent logEvent) {
		ArgumentNullException.ThrowIfNull(logEvent);
		this._buffer.Add(ToEntry(logEvent));
	}

	/// <summary>
	/// Serilog のログイベントをログバッファの形式へ変換します。
	/// </summary>
	/// <param name="logEvent">変換するログイベント</param>
	/// <returns>変換したログ</returns>
	internal static AppLogEntry ToEntry(LogEvent logEvent) {
		var exception = logEvent.Exception;
		return new AppLogEntry {
			Timestamp = logEvent.Timestamp,
			Level = ToAppLogLevel(logEvent.Level),
			Category = GetScalarString(logEvent, SourceContextPropertyName),
			Message = logEvent.RenderMessage(CultureInfo.InvariantCulture),
			ThreadId = GetScalarInt(logEvent, ThreadIdPropertyName),
			ExceptionType = exception?.GetType().FullName,
			ExceptionDetail = exception?.ToString()
		};
	}

	/// <summary>
	/// Serilog のログレベルをアプリのログレベルへ変換します。
	/// </summary>
	/// <param name="level">Serilog のログレベル</param>
	/// <returns>アプリのログレベル</returns>
	internal static AppLogLevel ToAppLogLevel(LogEventLevel level) {
		return level switch {
			LogEventLevel.Verbose => AppLogLevel.Verbose,
			LogEventLevel.Debug => AppLogLevel.Debug,
			LogEventLevel.Information => AppLogLevel.Information,
			LogEventLevel.Warning => AppLogLevel.Warning,
			LogEventLevel.Error => AppLogLevel.Error,
			LogEventLevel.Fatal => AppLogLevel.Fatal,
			_ => AppLogLevel.Information
		};
	}

	/// <summary>
	/// スカラー値のプロパティを文字列として取り出します（引用符は付けない）。
	/// </summary>
	/// <param name="logEvent">ログイベント</param>
	/// <param name="propertyName">プロパティ名</param>
	/// <returns>プロパティの値。存在しない場合は <c>null</c></returns>
	private static string? GetScalarString(LogEvent logEvent, string propertyName) {
		if (!logEvent.Properties.TryGetValue(propertyName, out var value) || value is not ScalarValue { Value: { } raw }) {
			return null;
		}
		return Convert.ToString(raw, CultureInfo.InvariantCulture);
	}

	/// <summary>
	/// スカラー値のプロパティを整数として取り出します。
	/// </summary>
	/// <param name="logEvent">ログイベント</param>
	/// <param name="propertyName">プロパティ名</param>
	/// <returns>プロパティの値。存在しないか整数でない場合は <c>null</c></returns>
	private static int? GetScalarInt(LogEvent logEvent, string propertyName) {
		if (!logEvent.Properties.TryGetValue(propertyName, out var value) || value is not ScalarValue scalar) {
			return null;
		}
		return scalar.Value switch {
			int i => i,
			long l when l is >= int.MinValue and <= int.MaxValue => (int)l,
			_ => null
		};
	}
}