using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Objects;
using MediaDeck.Core.Services.Logging;
using MediaDeck.ViewModels.Panes.StatusPanes;
using Shouldly;

namespace MediaDeck.Core.Tests.ViewModels.Panes.StatusPanes;

/// <summary>
/// <see cref="LogErrorIndicatorViewModel"/> の単体テスト
/// </summary>
public sealed class LogErrorIndicatorViewModelTests : IDisposable {
	private readonly SynchronizationContext? _previousContext;

	/// <summary>
	/// UI スレッドの代わりにその場で実行する同期コンテキストを設定します。
	/// </summary>
	public LogErrorIndicatorViewModelTests() {
		this._previousContext = SynchronizationContext.Current;
		SynchronizationContext.SetSynchronizationContext(new InlineSynchronizationContext());
	}

	/// <summary>
	/// 同期コンテキストを元に戻します。
	/// </summary>
	public void Dispose() {
		SynchronizationContext.SetSynchronizationContext(this._previousContext);
	}

	/// <summary>
	/// エラーの記録とクリアに合わせて、件数・表示・ツールチップが変わることを検証します。
	/// </summary>
	[Fact]
	public void ErrorCount_FollowsBuffer() {
		using var buffer = new AppLogBuffer(10);
		using var vm = new LogErrorIndicatorViewModel(buffer, new StubStringProvider());
		vm.HasErrors.Value.ShouldBeFalse();

		buffer.Add(CreateEntry(AppLogLevel.Warning));
		vm.HasErrors.Value.ShouldBeFalse();

		buffer.Add(CreateEntry(AppLogLevel.Error));
		buffer.Add(CreateEntry(AppLogLevel.Fatal));
		vm.ErrorCount.Value.ShouldBe(2);
		vm.HasErrors.Value.ShouldBeTrue();
		vm.ErrorCountText.Value.ShouldBe("2");
		vm.ToolTip.Value.ShouldBe("StatusBar_LogErrors_ToolTipFormat");

		buffer.Clear();
		vm.ErrorCount.Value.ShouldBe(0);
		vm.HasErrors.Value.ShouldBeFalse();
	}

	/// <summary>
	/// 作成前に記録されていたエラーの件数が最初から表示されることを検証します。
	/// </summary>
	[Fact]
	public void Constructor_ReflectsExistingErrors() {
		using var buffer = new AppLogBuffer(10);
		buffer.Add(CreateEntry(AppLogLevel.Error));

		using var vm = new LogErrorIndicatorViewModel(buffer, new StubStringProvider());

		vm.ErrorCount.Value.ShouldBe(1);
		vm.HasErrors.Value.ShouldBeTrue();
	}

	/// <summary>
	/// 100 件以上は「99+」と表示されることを検証します。
	/// </summary>
	[Theory]
	[InlineData(0, "0")]
	[InlineData(99, "99")]
	[InlineData(100, "99+")]
	public void FormatCount_CapsAt99(int count, string expected) {
		LogErrorIndicatorViewModel.FormatCount(count).ShouldBe(expected);
	}

	/// <summary>
	/// テスト用のログを作成します。
	/// </summary>
	/// <param name="level">ログレベル</param>
	/// <returns>作成したログ</returns>
	private static AppLogEntry CreateEntry(AppLogLevel level) {
		return new AppLogEntry {
			Timestamp = DateTimeOffset.Now,
			Level = level,
			Message = "message"
		};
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