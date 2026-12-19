using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces.Services;
using MediaDeck.Composition.Objects;
using MediaDeck.Core.Services.Logging;
using MediaDeck.ViewModels.Help;
using Moq;
using Shouldly;

namespace MediaDeck.Core.Tests.ViewModels.Help;

/// <summary>
/// <see cref="LogConsoleWindowViewModel"/> の単体テスト
/// </summary>
public sealed class LogConsoleWindowViewModelTests : IDisposable {
	private const string EnvironmentInfo = "App Version: 9.9.9";
	private readonly SynchronizationContext? _previousContext;
	private readonly StubAppPathProvider _appPathProvider = new();
	private readonly Mock<IClipboardService> _clipboard = new();
	private readonly Mock<IFeedbackService> _feedback = new();
	private readonly List<string> _copiedTexts = [];

	/// <summary>
	/// UI スレッドの代わりにその場で実行する同期コンテキストを設定します。
	/// </summary>
	public LogConsoleWindowViewModelTests() {
		this._previousContext = SynchronizationContext.Current;
		SynchronizationContext.SetSynchronizationContext(new InlineSynchronizationContext());
		this._feedback.Setup(x => x.GetEnvironmentInfo()).Returns(EnvironmentInfo);
		this._clipboard.Setup(x => x.SetText(It.IsAny<string>())).Callback<string>(this._copiedTexts.Add);
	}

	/// <summary>
	/// 同期コンテキストを元に戻し、一時ディレクトリを削除します。
	/// </summary>
	public void Dispose() {
		SynchronizationContext.SetSynchronizationContext(this._previousContext);
		this._appPathProvider.Cleanup();
	}

	/// <summary>
	/// 画面を開く前に記録されたログが読み込まれ、既定では警告以上だけが表示されることを検証します。
	/// </summary>
	[Fact]
	public void Constructor_LoadsExistingLogsAndShowsWarningOrAboveByDefault() {
		using var buffer = new AppLogBuffer(10);
		Add(buffer, "info", AppLogLevel.Information);
		Add(buffer, "warning", AppLogLevel.Warning);
		Add(buffer, "error", AppLogLevel.Error);

		using var vm = this.CreateViewModel(buffer);

		vm.SelectedLevelFilter.Value.Value.ShouldBe(AppLogLevel.Warning);
		vm.Entries.Select(x => x.Message).ShouldBe(["warning", "error"]);
		vm.TotalCount.Value.ShouldBe(3);
		vm.FilteredCount.Value.ShouldBe(2);
		vm.MaskUserInformation.Value.ShouldBeTrue();
		vm.IncludeEnvironmentInfo.Value.ShouldBeTrue();
		vm.IsAutoScrollEnabled.Value.ShouldBeTrue();
	}

	/// <summary>
	/// 画面を開いた後に記録されたログが一覧の末尾へ追加されることを検証します。
	/// </summary>
	[Fact]
	public void NewLogs_AreAppendedLive() {
		using var buffer = new AppLogBuffer(10);
		using var vm = this.CreateViewModel(buffer);

		Add(buffer, "first error", AppLogLevel.Error);
		Add(buffer, "second warning", AppLogLevel.Warning);

		vm.Entries.Select(x => x.Message).ShouldBe(["first error", "second warning"]);
		vm.TotalCount.Value.ShouldBe(2);
	}

	/// <summary>
	/// レベルの絞り込みを切り替えると、表示するログが変わることを検証します。
	/// </summary>
	[Fact]
	public void SelectedLevelFilter_ChangesVisibleEntries() {
		using var buffer = new AppLogBuffer(10);
		Add(buffer, "info", AppLogLevel.Information);
		Add(buffer, "warning", AppLogLevel.Warning);
		Add(buffer, "fatal", AppLogLevel.Fatal);
		using var vm = this.CreateViewModel(buffer);

		vm.SelectedLevelFilter.Value = vm.LevelFilters.Single(x => x.Value == AppLogLevel.Error);
		vm.Entries.Select(x => x.Message).ShouldBe(["fatal"]);

		vm.SelectedLevelFilter.Value = vm.LevelFilters.Single(x => x.Value == AppLogLevel.Verbose);
		vm.Entries.Select(x => x.Message).ShouldBe(["info", "warning", "fatal"]);
		vm.FilteredCount.Value.ShouldBe(3);
	}

	/// <summary>
	/// キーワードでメッセージ・発生源・例外の詳細を大文字小文字を区別せずに絞り込めることを検証します。
	/// </summary>
	[Fact]
	public void SearchText_FiltersByMessageCategoryAndExceptionIgnoringCase() {
		using var buffer = new AppLogBuffer(10);
		Add(buffer, "サムネイルの作成に失敗", AppLogLevel.Error);
		Add(buffer, "別のエラー", AppLogLevel.Error, category: "MediaDeck.Thumbnail.Creator");
		Add(buffer, "例外つき", AppLogLevel.Error, exceptionDetail: "System.IO.IOException: thumbnail locked");
		Add(buffer, "関係ないエラー", AppLogLevel.Error);
		using var vm = this.CreateViewModel(buffer);

		vm.SearchText.Value = "  THUMBNAIL ";

		vm.Entries.Select(x => x.Message).ShouldBe(["別のエラー", "例外つき"]);

		vm.SearchText.Value = "サムネイル";
		vm.Entries.Select(x => x.Message).ShouldBe(["サムネイルの作成に失敗"]);

		vm.SearchText.Value = string.Empty;
		vm.FilteredCount.Value.ShouldBe(4);
	}

	/// <summary>
	/// 一覧がバッファの保持件数を超えないよう古いログから取り除かれ、取り除いたログを選択していた場合は選択が外れることを検証します。
	/// </summary>
	[Fact]
	public void NewLogs_OverCapacity_TrimOldestAndClearRemovedSelection() {
		using var buffer = new AppLogBuffer(2);
		Add(buffer, "e1", AppLogLevel.Error);
		Add(buffer, "e2", AppLogLevel.Error);
		using var vm = this.CreateViewModel(buffer);
		vm.SelectedEntries.Value = [.. vm.Entries.Select(x => x)];

		Add(buffer, "e3", AppLogLevel.Error);

		vm.Entries.Select(x => x.Message).ShouldBe(["e2", "e3"]);
		vm.SelectedEntries.Value.Select(x => x.Message).ShouldBe(["e2"]);
		vm.HasSelectedEntries.Value.ShouldBeTrue();

		Add(buffer, "e4", AppLogLevel.Error);

		vm.SelectedEntries.Value.ShouldBeEmpty();
		vm.HasSelectedEntries.Value.ShouldBeFalse();
	}

	/// <summary>
	/// ログを選択すると、例外の詳細を含む全文が表示されることを検証します。
	/// </summary>
	[Fact]
	public void SelectedEntry_ShowsFullDetailIncludingException() {
		using var buffer = new AppLogBuffer(10);
		Add(buffer, "失敗しました", AppLogLevel.Error, exceptionDetail: "System.Exception: boom" + Environment.NewLine + "   at Foo.Bar()");
		using var vm = this.CreateViewModel(buffer);

		vm.SelectedEntries.Value = [vm.Entries.Single()];

		vm.HasSelectedEntries.Value.ShouldBeTrue();
		vm.SelectedEntriesDetail.Value.ShouldContain("失敗しました");
		vm.SelectedEntriesDetail.Value.ShouldContain("   at Foo.Bar()");
	}

	/// <summary>
	/// 複数のログを選択すると、選んだ順に関係なく記録された順で詳細が並ぶことを検証します。
	/// </summary>
	[Fact]
	public void SelectedEntries_Multiple_ShowsDetailsInRecordedOrder() {
		using var buffer = new AppLogBuffer(10);
		Add(buffer, "first", AppLogLevel.Error, exceptionDetail: "System.Exception: one");
		Add(buffer, "second", AppLogLevel.Warning);
		Add(buffer, "third", AppLogLevel.Error);
		using var vm = this.CreateViewModel(buffer);
		var entries = vm.Entries.Select(x => x).ToArray();

		vm.SelectedEntries.Value = [entries[2], entries[0]];

		var lines = vm.SelectedEntriesDetail.Value.Split(Environment.NewLine);
		lines.Length.ShouldBe(3);
		lines[0].ShouldEndWith("first");
		lines[1].ShouldBe("System.Exception: one");
		lines[2].ShouldEndWith("third");

		vm.SelectedEntries.Value = [];
		vm.SelectedEntriesDetail.Value.ShouldBeEmpty();
		vm.HasSelectedEntries.Value.ShouldBeFalse();
	}

	/// <summary>
	/// 選択中のログをコピーすると、環境情報を添えてユーザー名を伏せたテキストがクリップボードへ入ることを検証します。
	/// </summary>
	[Fact]
	public void CopySelectedCommand_CopiesMaskedTextWithEnvironment() {
		var profile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
		profile.ShouldNotBeNullOrWhiteSpace();
		using var buffer = new AppLogBuffer(10);
		Add(buffer, $"開けません: {Path.Combine(profile, "photo.jpg")}", AppLogLevel.Error);
		using var vm = this.CreateViewModel(buffer);

		vm.CopySelectedCommand.CanExecute().ShouldBeFalse();
		vm.SelectedEntries.Value = [vm.Entries.Single()];
		vm.CopySelectedCommand.CanExecute().ShouldBeTrue();
		vm.CopySelectedCommand.Execute(R3.Unit.Default);

		var text = this._copiedTexts.ShouldHaveSingleItem();
		text.ShouldStartWith("--- Environment ---");
		text.ShouldContain(EnvironmentInfo);
		text.ShouldContain(Path.Combine("%USERPROFILE%", "photo.jpg"));
		text.ShouldNotContain(profile);
		vm.StatusMessage.Value.ShouldBe("LogConsole_CopiedSelectedFormat");
	}

	/// <summary>
	/// 複数選択したログを、選んだ順に関係なく記録された順でまとめてコピーできることを検証します。
	/// </summary>
	[Fact]
	public void CopySelectedCommand_Multiple_CopiesAllSelectedInRecordedOrder() {
		using var buffer = new AppLogBuffer(10);
		Add(buffer, "error1", AppLogLevel.Error);
		Add(buffer, "error2", AppLogLevel.Error);
		Add(buffer, "error3", AppLogLevel.Error);
		using var vm = this.CreateViewModel(buffer);
		vm.IncludeEnvironmentInfo.Value = false;
		var entries = vm.Entries.Select(x => x).ToArray();
		vm.SelectedEntries.Value = [entries[2], entries[0]];

		vm.CopySelectedCommand.Execute(R3.Unit.Default);

		var lines = this._copiedTexts.ShouldHaveSingleItem().Split(Environment.NewLine);
		lines.Length.ShouldBe(2);
		lines[0].ShouldEndWith("error1");
		lines[1].ShouldEndWith("error3");
		vm.StatusMessage.Value.ShouldBe("LogConsole_CopiedSelectedFormat");
	}

	/// <summary>
	/// 絞り込み後のログをまとめてコピーでき、伏せる・環境情報を添える設定を外すとそのままのテキストになることを検証します。
	/// </summary>
	[Fact]
	public void CopyFilteredCommand_CopiesOnlyFilteredEntriesAsIsWhenOptionsAreOff() {
		var profile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
		using var buffer = new AppLogBuffer(10);
		Add(buffer, "info", AppLogLevel.Information);
		Add(buffer, $"error1 {profile}", AppLogLevel.Error);
		Add(buffer, "error2", AppLogLevel.Error);
		using var vm = this.CreateViewModel(buffer);
		vm.MaskUserInformation.Value = false;
		vm.IncludeEnvironmentInfo.Value = false;

		vm.CopyFilteredCommand.Execute(R3.Unit.Default);

		var lines = this._copiedTexts.ShouldHaveSingleItem().Split(Environment.NewLine);
		lines.Length.ShouldBe(2);
		lines[0].ShouldEndWith($"error1 {profile}");
		lines[1].ShouldEndWith("error2");
		vm.StatusMessage.Value.ShouldBe("LogConsole_CopiedFilteredFormat");
	}

	/// <summary>
	/// 絞り込み後のログがないときは、まとめてコピーできないことを検証します。
	/// </summary>
	[Fact]
	public void CopyFilteredCommand_CannotExecuteWhenNothingIsVisible() {
		using var buffer = new AppLogBuffer(10);
		Add(buffer, "info", AppLogLevel.Information);
		using var vm = this.CreateViewModel(buffer);

		vm.CopyFilteredCommand.CanExecute().ShouldBeFalse();

		Add(buffer, "error", AppLogLevel.Error);
		vm.CopyFilteredCommand.CanExecute().ShouldBeTrue();
	}

	/// <summary>
	/// クリップボードへのコピーに失敗したときは、失敗を伝えるメッセージになることを検証します。
	/// </summary>
	[Fact]
	public void CopyFilteredCommand_WhenClipboardFails_ShowsFailureMessage() {
		this._clipboard.Setup(x => x.SetText(It.IsAny<string>())).Throws(new InvalidOperationException("clipboard busy"));
		using var buffer = new AppLogBuffer(10);
		Add(buffer, "error", AppLogLevel.Error);
		using var vm = this.CreateViewModel(buffer);

		vm.CopyFilteredCommand.Execute(R3.Unit.Default);

		vm.StatusMessage.Value.ShouldBe("LogConsole_CopyFailed");
	}

	/// <summary>
	/// クリアすると、バッファと一覧・選択・エラー件数が空になることを検証します。
	/// </summary>
	[Fact]
	public void ClearCommand_ClearsBufferListAndSelection() {
		using var buffer = new AppLogBuffer(10);
		using var vm = this.CreateViewModel(buffer);
		vm.ClearCommand.CanExecute().ShouldBeFalse();
		Add(buffer, "error", AppLogLevel.Error);
		vm.SelectedEntries.Value = [vm.Entries.Single()];

		vm.ClearCommand.CanExecute().ShouldBeTrue();
		vm.ClearCommand.Execute(R3.Unit.Default);

		vm.Entries.ShouldBeEmpty();
		vm.TotalCount.Value.ShouldBe(0);
		vm.SelectedEntries.Value.ShouldBeEmpty();
		buffer.GetSnapshot().ShouldBeEmpty();
		buffer.ErrorCount.CurrentValue.ShouldBe(0);
		vm.ClearCommand.CanExecute().ShouldBeFalse();
	}

	/// <summary>
	/// ログフォルダがないときは、フォルダを開かずにその旨を伝えることを検証します。
	/// </summary>
	[Fact]
	public void OpenLogFolderCommand_WhenFolderIsMissing_ShowsMessage() {
		using var buffer = new AppLogBuffer(10);
		using var vm = this.CreateViewModel(buffer);

		vm.LogFolderPath.ShouldBe(Path.Combine(this._appPathProvider.BaseDirectory, "log"));
		vm.OpenLogFolderCommand.Execute(R3.Unit.Default);

		vm.StatusMessage.Value.ShouldBe("LogConsole_LogFolderNotFound");
	}

	/// <summary>
	/// 絞り込み条件の判定がレベルとキーワードの両方を満たすときだけ一致することを検証します。
	/// </summary>
	[Theory]
	[InlineData(AppLogLevel.Warning, AppLogLevel.Warning, "", true)]
	[InlineData(AppLogLevel.Information, AppLogLevel.Warning, "", false)]
	[InlineData(AppLogLevel.Error, AppLogLevel.Warning, "DISK", true)]
	[InlineData(AppLogLevel.Error, AppLogLevel.Warning, "network", false)]
	public void Matches_ChecksLevelAndKeyword(AppLogLevel level, AppLogLevel minimumLevel, string keyword, bool expected) {
		var entry = new AppLogEntry {
			Timestamp = DateTimeOffset.Now,
			Level = level,
			Message = "disk error"
		};

		LogConsoleWindowViewModel.Matches(entry, minimumLevel, keyword).ShouldBe(expected);
	}

	/// <summary>
	/// テスト対象の ViewModel を作成します。
	/// </summary>
	/// <param name="buffer">ログバッファ</param>
	/// <returns>作成した ViewModel</returns>
	private LogConsoleWindowViewModel CreateViewModel(AppLogBuffer buffer) {
		return new LogConsoleWindowViewModel(buffer, this._feedback.Object, this._clipboard.Object, this._appPathProvider, new StubStringProvider());
	}

	/// <summary>
	/// バッファへログを追加します。
	/// </summary>
	/// <param name="buffer">ログバッファ</param>
	/// <param name="message">メッセージ</param>
	/// <param name="level">ログレベル</param>
	/// <param name="category">発生源</param>
	/// <param name="exceptionDetail">例外の詳細</param>
	private static void Add(AppLogBuffer buffer, string message, AppLogLevel level, string? category = null, string? exceptionDetail = null) {
		buffer.Add(new AppLogEntry {
			Timestamp = DateTimeOffset.Now,
			Level = level,
			Message = message,
			Category = category,
			ExceptionType = exceptionDetail == null ? null : "System.Exception",
			ExceptionDetail = exceptionDetail
		});
	}

	/// <summary>
	/// 投稿された処理をその場で実行する同期コンテキスト
	/// </summary>
	private sealed class InlineSynchronizationContext : SynchronizationContext {
		/// <inheritdoc />
		public override void Post(SendOrPostCallback d, object? state) {
			d(state);
		}

		/// <inheritdoc />
		public override void Send(SendOrPostCallback d, object? state) {
			d(state);
		}
	}
}