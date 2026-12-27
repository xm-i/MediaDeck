using System.Globalization;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Objects;
using MediaDeck.Core.Services.Logging;
using Shouldly;

namespace MediaDeck.Core.Tests.Services.Logging;

/// <summary>
/// <see cref="AppLogTextFormatter"/> の単体テスト
/// </summary>
public sealed class AppLogTextFormatterTests {
	private static readonly DateTimeOffset _timestamp = new DateTimeOffset(2026, 12, 18, 14, 3, 21, 45, TimeSpan.Zero);

	/// <summary>
	/// 見出し行に日時・レベル・スレッド ID・メッセージ・発生源が含まれることを検証します。
	/// </summary>
	[Fact]
	public void FormatHeader_ContainsTimestampLevelThreadMessageAndCategory() {
		var entry = new AppLogEntry {
			Timestamp = _timestamp,
			Level = AppLogLevel.Warning,
			Message = "読み込みに失敗しました",
			Category = "MediaDeck.Core.FileReader",
			ThreadId = 7
		};

		var header = AppLogTextFormatter.FormatHeader(entry);

		header.ShouldBe(string.Create(CultureInfo.InvariantCulture, $"{_timestamp.ToLocalTime():yyyy-MM-dd HH:mm:ss.fff} [WARN] (07) 読み込みに失敗しました <MediaDeck.Core.FileReader>"));
	}

	/// <summary>
	/// 例外のあるログは、見出し行の次の行から例外の詳細が続くことを検証します。
	/// </summary>
	[Fact]
	public void FormatEntry_WithException_AppendsDetailOnNextLines() {
		var entry = new AppLogEntry {
			Timestamp = _timestamp,
			Level = AppLogLevel.Error,
			Message = "失敗",
			ExceptionType = "System.IO.IOException",
			ExceptionDetail = "System.IO.IOException: disk error" + Environment.NewLine + "   at Foo.Bar()" + Environment.NewLine
		};

		var lines = AppLogTextFormatter.FormatEntry(entry).Split(Environment.NewLine);

		lines.Length.ShouldBe(3);
		lines[0].ShouldEndWith("[EROR] 失敗");
		lines[1].ShouldBe("System.IO.IOException: disk error");
		lines[2].ShouldBe("   at Foo.Bar()");
	}

	/// <summary>
	/// 共有用テキストは、環境情報を先頭に添え、ユーザー名を伏せて 1 件ずつ改行で区切ることを検証します。
	/// </summary>
	[Fact]
	public void FormatForSharing_WithEnvironmentAndMask_PrependsEnvironmentAndMasksUserName() {
		var profile = Path.Combine(Path.GetTempPath(), "Users", "taro");
		var entries = new[] {
			new AppLogEntry { Timestamp = _timestamp, Level = AppLogLevel.Error, Message = $"開けません: {Path.Combine(profile, "a.jpg")}" },
			new AppLogEntry { Timestamp = _timestamp, Level = AppLogLevel.Warning, Message = "再試行します" }
		};

		var text = AppLogTextFormatter.FormatForSharing(entries, new AppLogShareOptions {
			MaskUserInformation = true,
			UserProfilePath = profile,
			EnvironmentInfo = "App Version: 1.2.0.0"
		});

		var lines = text.Split(Environment.NewLine);
		lines.Length.ShouldBe(5);
		lines[0].ShouldBe("--- Environment ---");
		lines[1].ShouldBe("App Version: 1.2.0.0");
		lines[2].ShouldBe("--- Logs ---");
		lines[3].ShouldEndWith($"開けません: {Path.Combine("%USERPROFILE%", "a.jpg")}");
		lines[4].ShouldEndWith("[WARN] 再試行します");
		text.ShouldNotContain("taro");
	}

	/// <summary>
	/// 伏せない設定で環境情報もない場合は、ログだけをそのまま並べることを検証します。
	/// </summary>
	[Fact]
	public void FormatForSharing_WithoutEnvironmentOrMask_ReturnsOnlyLogsAsIs() {
		var entries = new[] {
			new AppLogEntry { Timestamp = _timestamp, Level = AppLogLevel.Error, Message = "/Users/taro/a.jpg" }
		};

		var text = AppLogTextFormatter.FormatForSharing(entries, new AppLogShareOptions {
			MaskUserInformation = false,
			UserProfilePath = "/Users/taro"
		});

		text.ShouldNotContain("--- Environment ---");
		text.ShouldEndWith("[EROR] /Users/taro/a.jpg");
	}

	/// <summary>
	/// ログがない場合は空文字列になることを検証します。
	/// </summary>
	[Fact]
	public void FormatForSharing_WithNoEntries_ReturnsEmpty() {
		AppLogTextFormatter.FormatForSharing([], new AppLogShareOptions()).ShouldBe(string.Empty);
	}
}