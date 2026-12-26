using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces.MediaItemTypes.Models;
using MediaDeck.Composition.Interfaces.MediaItemTypes.ViewModels;
using MediaDeck.Composition.Interfaces.Services;
using MediaDeck.Core.Tests.Models.Files.Sort;
using MediaDeck.ViewModels.Panes.ViewerPanes;
using Moq;
using R3;
using Shouldly;

namespace MediaDeck.Core.Tests.ViewModels.Panes.ViewerPanes;

/// <summary>
/// <see cref="DetailViewHistoryRecorder"/> の単体テスト。
/// </summary>
public sealed class DetailViewHistoryRecorderTests {
	/// <summary>
	/// 3 秒以上表示したファイルだけを記録し、途中で切り替えたファイルは記録しないことを検証します。
	/// </summary>
	[Fact]
	public void Start_RecordsOnlyFilesDisplayedLongEnough() {
		using var env = new TestEnvironment();
		using var recording = env.Start();

		env.Display(1);
		env.Advance(2.9);
		env.Display(2);
		env.Advance(2.9);
		env.Recorded.ShouldBeEmpty();
		env.Advance(0.1);
		env.Recorded.ShouldBe([2]);
		env.Advance(60);
		env.Recorded.ShouldBe([2]);

		// 別のファイルを見てから戻った場合は、もう一度開いたものとする
		env.Display(3);
		env.Advance(3);
		env.Display(2);
		env.Advance(3);
		env.Recorded.ShouldBe([2, 3, 2]);
	}

	/// <summary>
	/// 検索し直して同じファイルのモデルが作り直されても、もう一度記録しないことを検証します。
	/// </summary>
	[Fact]
	public void Start_WhenModelIsRecreated_DoesNotRecordAgain() {
		using var env = new TestEnvironment();
		using var recording = env.Start();
		env.Display(1);
		env.Advance(3);

		env.Display(null);
		env.Display(1);
		env.Advance(3);

		env.Recorded.ShouldBe([1]);
	}

	/// <summary>
	/// 表示をやめたとき・タブを閉じたとき・記録の直前に切り替えたときは、記録しないことを検証します。
	/// </summary>
	[Fact]
	public void Start_WhenNoLongerDisplayed_DoesNotRecord() {
		using var env = new TestEnvironment();
		using (env.Start()) {
			env.Display(1);
			env.Advance(1);
		}
		env.Advance(3);
		env.Recorded.ShouldBeEmpty();

		using (env.Start()) {
			// 時間が来た通知が UI スレッドで処理される前に切り替える
			env.Advance(3, runUiThread: false);
			env.Display(2);
			env.RunUiThread();
			env.Recorded.ShouldBeEmpty();

			env.CloseTab();
			env.Advance(3);
			env.Recorded.ShouldBeEmpty();
		}
	}

	/// <summary>
	/// 表示中のファイルと時刻を手で進められるテスト環境。
	/// </summary>
	private sealed class TestEnvironment : IDisposable {
		private readonly ManualSynchronizationContext _uiThread = new();
		private readonly ManualTimerProvider _timeProvider = new();
		private readonly ReactiveProperty<IMediaItemViewModel?> _displayedFile = new(null);
		private readonly DetailViewHistoryRecorder _recorder;

		/// <summary>記録を受け取るサービスを差し替えて準備します。</summary>
		public TestEnvironment() {
			var service = new Mock<IMediaViewHistoryService>();
			service.Setup(x => x.Record(It.IsAny<IMediaItemModel>(), MediaViewSource.DetailViewer))
				.Callback<IMediaItemModel, MediaViewSource>((file, _) => this.Recorded.Add(file.Id));
			this._recorder = new DetailViewHistoryRecorder(service.Object, this._timeProvider);
		}

		/// <summary>記録されたファイルの ID</summary>
		public List<long> Recorded {
			get;
		} = [];

		/// <summary>記録を始めます。</summary>
		public IDisposable Start() {
			return this._recorder.Start(this._displayedFile);
		}

		/// <summary>表示するファイルを切り替えます。モデルは毎回新しく作ります。</summary>
		public void Display(long? id) {
			this._displayedFile.Value = id is { } value ? Mock.Of<IMediaItemViewModel>(x => x.FileModel == new TestFileModel { Id = value }) : null;
			this.RunUiThread();
		}

		/// <summary>時間を進めます。</summary>
		public void Advance(double seconds, bool runUiThread = true) {
			this._timeProvider.Advance(TimeSpan.FromSeconds(seconds));
			if (runUiThread) {
				this.RunUiThread();
			}
		}

		/// <summary>UI スレッドにためた処理を実行します。</summary>
		public void RunUiThread() {
			this._uiThread.RunAll();
		}

		/// <summary>タブを閉じたときと同じく、表示中のファイルの通知を終えます。</summary>
		public void CloseTab() {
			this._displayedFile.Dispose();
			this.RunUiThread();
		}

		/// <inheritdoc />
		public void Dispose() {
			this._displayedFile.Dispose();
			this._uiThread.Dispose();
		}
	}

	/// <summary>
	/// 手で進めた時間に合わせてタイマーを動かす、テスト用の時刻の取得元。
	/// </summary>
	private sealed class ManualTimerProvider : TimeProvider {
		private readonly List<ManualTimer> _timers = [];
		private DateTimeOffset _now = new(2026, 12, 26, 0, 0, 0, TimeSpan.Zero);

		/// <inheritdoc />
		public override DateTimeOffset GetUtcNow() {
			return this._now;
		}

		/// <inheritdoc />
		public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period) {
			var timer = new ManualTimer(this, callback, state);
			this._timers.Add(timer);
			timer.Change(dueTime, period);
			return timer;
		}

		/// <summary>時間を進めて、時間が来たタイマーを 1 回ずつ動かします。</summary>
		public void Advance(TimeSpan time) {
			this._now += time;
			foreach (var timer in this._timers.ToArray()) {
				timer.InvokeIfDue();
			}
		}

		/// <summary>
		/// 1 回だけ動くタイマー。
		/// </summary>
		private sealed class ManualTimer(ManualTimerProvider owner, TimerCallback callback, object? state) : ITimer {
			private DateTimeOffset? _dueAt;

			/// <inheritdoc />
			public bool Change(TimeSpan dueTime, TimeSpan period) {
				this._dueAt = dueTime == Timeout.InfiniteTimeSpan ? null : owner._now + dueTime;
				return true;
			}

			/// <summary>時間が来ていれば動かします。</summary>
			public void InvokeIfDue() {
				if (this._dueAt <= owner._now) {
					this._dueAt = null;
					callback(state);
				}
			}

			/// <inheritdoc />
			public void Dispose() {
				this._dueAt = null;
			}

			/// <inheritdoc />
			public ValueTask DisposeAsync() {
				this.Dispose();
				return ValueTask.CompletedTask;
			}
		}
	}
}