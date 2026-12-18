using MediaDeck.Composition.Enum;
using MediaDeck.Core.Services.Logging;
using Serilog;
using Serilog.Events;
using Serilog.Parsing;
using Shouldly;

namespace MediaDeck.Core.Tests.Services.Logging;

/// <summary>
/// <see cref="AppLogBufferSink"/> の単体テスト
/// </summary>
public sealed class AppLogBufferSinkTests {
	/// <summary>
	/// Serilog のロガーから書き込んだログが、メッセージ・発生源・スレッド ID・例外の詳細とともにバッファへ入ることを検証します。
	/// </summary>
	[Fact]
	public void Emit_ThroughLogger_WritesConvertedEntryToBuffer() {
		using var buffer = new AppLogBuffer(10);
		using var logger = new LoggerConfiguration()
			.MinimumLevel.Verbose()
			.WriteTo.Sink(new AppLogBufferSink(buffer))
			.CreateLogger();

		var exception = CreateThrownException();
		logger.ForContext("SourceContext", "MediaDeck.Core.Services.FileRegistrar")
			.ForContext("ThreadId", 12)
			.Error(exception, "ファイルの登録に失敗しました。{Count} 件", 3);

		var entry = buffer.GetSnapshot().ShouldHaveSingleItem();
		entry.Level.ShouldBe(AppLogLevel.Error);
		entry.Message.ShouldBe("ファイルの登録に失敗しました。3 件");
		entry.Category.ShouldBe("MediaDeck.Core.Services.FileRegistrar");
		entry.ThreadId.ShouldBe(12);
		entry.ExceptionType.ShouldBe(typeof(InvalidOperationException).FullName);
		entry.ExceptionDetail.ShouldNotBeNull();
		entry.ExceptionDetail.ShouldContain("登録対象が見つかりません");
		entry.ExceptionDetail.ShouldContain(nameof(CreateThrownException));
		entry.HasException.ShouldBeTrue();
		buffer.ErrorCount.CurrentValue.ShouldBe(1);
	}

	/// <summary>
	/// 発生源や例外のないログは、それぞれ <c>null</c> として変換されることを検証します。
	/// </summary>
	[Fact]
	public void ToEntry_WithoutContextOrException_LeavesOptionalFieldsNull() {
		var logEvent = new LogEvent(
			DateTimeOffset.Now,
			LogEventLevel.Information,
			null,
			new MessageTemplateParser().Parse("起動しました"),
			[]);

		var entry = AppLogBufferSink.ToEntry(logEvent);

		entry.Message.ShouldBe("起動しました");
		entry.Category.ShouldBeNull();
		entry.ThreadId.ShouldBeNull();
		entry.ExceptionType.ShouldBeNull();
		entry.ExceptionDetail.ShouldBeNull();
		entry.HasException.ShouldBeFalse();
	}

	/// <summary>
	/// Serilog の各ログレベルが対応するアプリのログレベルに変換されることを検証します。
	/// </summary>
	[Theory]
	[InlineData(LogEventLevel.Verbose, AppLogLevel.Verbose)]
	[InlineData(LogEventLevel.Debug, AppLogLevel.Debug)]
	[InlineData(LogEventLevel.Information, AppLogLevel.Information)]
	[InlineData(LogEventLevel.Warning, AppLogLevel.Warning)]
	[InlineData(LogEventLevel.Error, AppLogLevel.Error)]
	[InlineData(LogEventLevel.Fatal, AppLogLevel.Fatal)]
	public void ToAppLogLevel_MapsEachLevel(LogEventLevel level, AppLogLevel expected) {
		AppLogBufferSink.ToAppLogLevel(level).ShouldBe(expected);
	}

	/// <summary>
	/// スタックトレースを持つ例外を作成します。
	/// </summary>
	/// <returns>送出済みの例外</returns>
	private static InvalidOperationException CreateThrownException() {
		try {
			throw new InvalidOperationException("登録対象が見つかりません");
		} catch (InvalidOperationException ex) {
			return ex;
		}
	}
}