using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Objects;
using MediaDeck.Core.Services.Logging;
using R3;
using Shouldly;

namespace MediaDeck.Core.Tests.Services.Logging;

/// <summary>
/// <see cref="AppLogBuffer"/> の単体テスト
/// </summary>
public sealed class AppLogBufferTests {
	/// <summary>
	/// 追加したログに 1 から始まる通し番号が割り当てられ、古い順に取得できることを検証します。
	/// </summary>
	[Fact]
	public void Add_AssignsSequenceAndKeepsInsertionOrder() {
		using var buffer = new AppLogBuffer(10);

		var first = buffer.Add(CreateEntry("first"));
		var second = buffer.Add(CreateEntry("second"));

		first.Sequence.ShouldBe(1);
		second.Sequence.ShouldBe(2);
		buffer.GetSnapshot().Select(x => x.Message).ShouldBe(["first", "second"]);
	}

	/// <summary>
	/// 保持件数を超えたときに、古いログから捨てられることを検証します。
	/// </summary>
	[Fact]
	public void Add_WhenOverCapacity_DropsOldestEntries() {
		using var buffer = new AppLogBuffer(3);

		for (var i = 1; i <= 5; i++) {
			buffer.Add(CreateEntry($"log{i}"));
		}

		buffer.GetSnapshot().Select(x => x.Message).ShouldBe(["log3", "log4", "log5"]);
		buffer.GetSnapshot().Select(x => x.Sequence).ShouldBe([3L, 4L, 5L]);
	}

	/// <summary>
	/// エラー件数がエラー以上のログだけを数え、古いエラーが捨てられると減ることを検証します。
	/// </summary>
	[Fact]
	public void ErrorCount_CountsErrorsAndFatalsAndDecreasesWhenEvicted() {
		using var buffer = new AppLogBuffer(3);

		buffer.Add(CreateEntry("error", AppLogLevel.Error));
		buffer.Add(CreateEntry("warning", AppLogLevel.Warning));
		buffer.Add(CreateEntry("fatal", AppLogLevel.Fatal));
		buffer.ErrorCount.CurrentValue.ShouldBe(2);

		// 最も古いエラーが押し出される
		buffer.Add(CreateEntry("info", AppLogLevel.Information));
		buffer.ErrorCount.CurrentValue.ShouldBe(1);

		// 警告が押し出されてもエラー件数は変わらない
		buffer.Add(CreateEntry("info2", AppLogLevel.Information));
		buffer.ErrorCount.CurrentValue.ShouldBe(1);
	}

	/// <summary>
	/// 追加したログが通知され、クリアすると件数が 0 になってクリアが通知されることを検証します。
	/// </summary>
	[Fact]
	public void EntryAddedAndCleared_AreNotified() {
		using var buffer = new AppLogBuffer(10);
		var added = new List<AppLogEntry>();
		var clearedCount = 0;
		using var addedSubscription = buffer.EntryAdded.Subscribe(added.Add);
		using var clearedSubscription = buffer.Cleared.Subscribe(_ => clearedCount++);

		buffer.Add(CreateEntry("error", AppLogLevel.Error));
		buffer.Clear();

		added.Count.ShouldBe(1);
		added[0].Sequence.ShouldBe(1);
		clearedCount.ShouldBe(1);
		buffer.GetSnapshot().ShouldBeEmpty();
		buffer.ErrorCount.CurrentValue.ShouldBe(0);

		// クリア後も通し番号は戻らない（表示側の重複判定に使うため）
		buffer.Add(CreateEntry("next")).Sequence.ShouldBe(2);
	}

	/// <summary>
	/// 複数のスレッドから同時に追加しても、件数と通し番号に抜けや重複がないことを検証します。
	/// </summary>
	[Fact]
	public async Task Add_FromMultipleThreads_KeepsConsistentSequenceAndCount() {
		using var buffer = new AppLogBuffer(10000);
		var notified = new List<long>();
		using var subscription = buffer.EntryAdded.Subscribe(entry => notified.Add(entry.Sequence));

		await Task.WhenAll(Enumerable.Range(0, 8).Select(t => Task.Run(() => {
			for (var i = 0; i < 500; i++) {
				buffer.Add(CreateEntry($"t{t}-{i}", (i % 10 == 0) ? AppLogLevel.Error : AppLogLevel.Information));
			}
		})));

		var snapshot = buffer.GetSnapshot();
		snapshot.Count.ShouldBe(4000);
		snapshot.Select(x => x.Sequence).ShouldBe(Enumerable.Range(1, 4000).Select(x => (long)x));
		// 通知も追加した順（通し番号の順）に届く
		notified.ShouldBe(Enumerable.Range(1, 4000).Select(x => (long)x));
		buffer.ErrorCount.CurrentValue.ShouldBe(400);
	}

	/// <summary>
	/// 保持件数に 0 以下を指定すると例外になることを検証します。
	/// </summary>
	[Theory]
	[InlineData(0)]
	[InlineData(-1)]
	public void Constructor_WithInvalidCapacity_Throws(int capacity) {
		Should.Throw<ArgumentOutOfRangeException>(() => new AppLogBuffer(capacity));
	}

	/// <summary>
	/// 破棄後に追加・クリアしても例外にならず、何も保持しないことを検証します。
	/// </summary>
	[Fact]
	public void AddAndClear_AfterDispose_DoNothing() {
		var buffer = new AppLogBuffer(10);
		buffer.Dispose();

		Should.NotThrow(() => buffer.Add(CreateEntry("after dispose")));
		Should.NotThrow(buffer.Clear);
		buffer.GetSnapshot().ShouldBeEmpty();
	}

	/// <summary>
	/// テスト用のログを作成します。
	/// </summary>
	/// <param name="message">メッセージ</param>
	/// <param name="level">ログレベル</param>
	/// <returns>作成したログ</returns>
	private static AppLogEntry CreateEntry(string message, AppLogLevel level = AppLogLevel.Information) {
		return new AppLogEntry {
			Timestamp = DateTimeOffset.Now,
			Level = level,
			Message = message
		};
	}
}