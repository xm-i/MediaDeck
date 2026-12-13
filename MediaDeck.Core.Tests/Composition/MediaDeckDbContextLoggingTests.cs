using MediaDeck.Composition.Database;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Logging;
using Shouldly;

namespace MediaDeck.Core.Tests.Composition;

/// <summary>
/// <see cref="MediaDeckDbContext"/> の SQL ログレベル格下げと
/// Debug / Release 相当のフィルタリング動作を検証するテスト。
/// </summary>
public sealed class MediaDeckDbContextLoggingTests : IDisposable {
	private readonly SqliteConnection _connection;

	/// <summary>
	/// テスト用のインメモリ SQLite 接続を初期化します。
	/// </summary>
	public MediaDeckDbContextLoggingTests() {
		this._connection = new SqliteConnection("DataSource=:memory:");
		this._connection.Open();
	}

	/// <summary>
	/// テストで使用した SQLite 接続を解放します。
	/// </summary>
	public void Dispose() {
		this._connection.Dispose();
	}

	/// <summary>
	/// 全レベル捕捉ロガーでクエリを実行した場合に <see cref="RelationalEventId.CommandExecuted"/> が
	/// <see cref="LogLevel.Debug"/> として記録され、<c>Microsoft.EntityFrameworkCore.Database.Command</c> カテゴリで
	/// <see cref="LogLevel.Information"/> 以上の通常クエリ実行ログが出力されないことを検証します。
	/// </summary>
	[Fact]
	public async Task QueryExecution_LogsCommandExecutedAsDebugAndDoesNotLogInformationCommand() {
		List<CapturedLogEntry> logs = [];
		using var loggerFactory = LoggerFactory.Create(builder => {
			builder.SetMinimumLevel(LogLevel.Trace);
			builder.AddProvider(new CaptureLoggerProvider(logs));
		});

		var options = new DbContextOptionsBuilder<MediaDeckDbContext>()
			.UseSqlite(this._connection)
			.UseLoggerFactory(loggerFactory)
			.Options;

		await using var db = new MediaDeckDbContext(options);
		await db.Database.EnsureCreatedAsync();

		logs.Clear();
		_ = await db.Tags.CountAsync();

		var commandExecutedLogs = logs
			.Where(x => x.EventId.Id == RelationalEventId.CommandExecuted.Id)
			.ToList();
		commandExecutedLogs.ShouldNotBeEmpty();
		commandExecutedLogs.ShouldAllBe(x => x.LogLevel == LogLevel.Debug);

		var infoOrHigherCommandLogs = logs
			.Where(x => x.CategoryName == "Microsoft.EntityFrameworkCore.Database.Command"
				&& x.LogLevel >= LogLevel.Information)
			.ToList();
		infoOrHigherCommandLogs.ShouldBeEmpty();
	}

	/// <summary>
	/// Debug ビルド相当のフィルタ設定下でクエリを実行した場合に
	/// <see cref="RelationalEventId.CommandExecuted"/> が <see cref="LogLevel.Debug"/> で出力され、
	/// <see cref="LogLevel.Trace"/> へ格下げした詳細イベントが出力されないことを検証します。
	/// </summary>
	[Fact]
	public async Task QueryExecution_WithDebugBuildFilter_LogsCommandExecutedOnlyWithoutTraceEvents() {
		List<CapturedLogEntry> logs = [];
		using var loggerFactory = LoggerFactory.Create(builder => {
			builder.SetMinimumLevel(LogLevel.Trace);
			builder.AddFilter("Microsoft.EntityFrameworkCore", LogLevel.Information);
			builder.AddFilter("Microsoft.EntityFrameworkCore.Database.Command", LogLevel.Debug);
			builder.AddProvider(new CaptureLoggerProvider(logs));
		});

		var options = new DbContextOptionsBuilder<MediaDeckDbContext>()
			.UseSqlite(this._connection)
			.UseLoggerFactory(loggerFactory)
			.Options;

		await using var db = new MediaDeckDbContext(options);
		await db.Database.EnsureCreatedAsync();

		logs.Clear();
		_ = await db.Tags.CountAsync();

		logs.Any(x => x.EventId.Id == RelationalEventId.CommandExecuted.Id && x.LogLevel == LogLevel.Debug)
			.ShouldBeTrue();

		int[] traceDowngradedEventIds = [
			RelationalEventId.CommandCreating.Id,
			RelationalEventId.CommandCreated.Id,
			RelationalEventId.CommandInitialized.Id,
			RelationalEventId.CommandExecuting.Id,
			RelationalEventId.DataReaderClosing.Id,
			RelationalEventId.DataReaderDisposing.Id
		];
		logs.Where(x => traceDowngradedEventIds.Contains(x.EventId.Id)).ShouldBeEmpty();
	}

	/// <summary>
	/// Release ビルド相当のフィルタ設定下で DB 初期化およびクエリを実行した場合に
	/// <c>Microsoft.EntityFrameworkCore</c> カテゴリのログが出力されないことを検証します。
	/// </summary>
	[Fact]
	public async Task DatabaseInitAndQuery_WithReleaseBuildFilter_EmitsNoEfCoreLogs() {
		List<CapturedLogEntry> logs = [];
		using var loggerFactory = LoggerFactory.Create(builder => {
			builder.SetMinimumLevel(LogLevel.Information);
			builder.AddFilter("Microsoft.EntityFrameworkCore", LogLevel.Warning);
			builder.AddProvider(new CaptureLoggerProvider(logs));
		});

		var options = new DbContextOptionsBuilder<MediaDeckDbContext>()
			.UseSqlite(this._connection)
			.UseLoggerFactory(loggerFactory)
			.Options;

		await using var db = new MediaDeckDbContext(options);
		await db.Database.EnsureCreatedAsync();
		_ = await db.Tags.CountAsync();

		logs.Where(x => x.CategoryName.StartsWith("Microsoft.EntityFrameworkCore", StringComparison.Ordinal))
			.ShouldBeEmpty();
	}

	/// <summary>
	/// Release ビルド相当のフィルタ設定下でも、不正な SQL 実行で例外が発生した場合は
	/// <see cref="RelationalEventId.CommandError"/> が <see cref="LogLevel.Error"/> で記録されることを検証します。
	/// </summary>
	[Fact]
	public async Task InvalidSqlExecution_WithReleaseBuildFilter_LogsCommandError() {
		List<CapturedLogEntry> logs = [];
		using var loggerFactory = LoggerFactory.Create(builder => {
			builder.SetMinimumLevel(LogLevel.Information);
			builder.AddFilter("Microsoft.EntityFrameworkCore", LogLevel.Warning);
			builder.AddProvider(new CaptureLoggerProvider(logs));
		});

		var options = new DbContextOptionsBuilder<MediaDeckDbContext>()
			.UseSqlite(this._connection)
			.UseLoggerFactory(loggerFactory)
			.Options;

		await using var db = new MediaDeckDbContext(options);
		await Should.ThrowAsync<SqliteException>(async () => {
			await db.Database.ExecuteSqlRawAsync("SELECT * FROM NonExistentTable_ForLoggingTest");
		});

		var errorLogs = logs
			.Where(x => x.EventId.Id == RelationalEventId.CommandError.Id)
			.ToList();
		errorLogs.ShouldNotBeEmpty();
		errorLogs.ShouldAllBe(x => x.LogLevel == LogLevel.Error);
	}

	/// <summary>
	/// 捕捉したログエントリを表すレコード。
	/// </summary>
	private sealed record CapturedLogEntry(
		string CategoryName,
		LogLevel LogLevel,
		EventId EventId,
		string Message);

	/// <summary>
	/// すべてのログをリストへ記録するテスト用 <see cref="ILoggerProvider"/>。
	/// </summary>
	private sealed class CaptureLoggerProvider(List<CapturedLogEntry> logs) : ILoggerProvider {
		/// <inheritdoc />
		public ILogger CreateLogger(string categoryName) {
			return new CaptureLogger(categoryName, logs);
		}

		/// <inheritdoc />
		public void Dispose() {
		}

		private sealed class CaptureLogger(string categoryName, List<CapturedLogEntry> logs) : ILogger {
			/// <inheritdoc />
			public IDisposable? BeginScope<TState>(TState state) where TState : notnull {
				return null;
			}

			/// <inheritdoc />
			public bool IsEnabled(LogLevel logLevel) {
				return true;
			}

			/// <inheritdoc />
			public void Log<TState>(
				LogLevel logLevel,
				EventId eventId,
				TState state,
				Exception? exception,
				Func<TState, Exception?, string> formatter) {
				logs.Add(new CapturedLogEntry(categoryName, logLevel, eventId, formatter(state, exception)));
			}
		}
	}
}