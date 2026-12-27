namespace MediaDeck.Core.Tests.WebViewer;

/// <summary>
/// テストから現在時刻を進められる <see cref="TimeProvider"/>。
/// </summary>
internal sealed class ManualTimeProvider : TimeProvider {
	/// <summary>
	/// 現在時刻
	/// </summary>
	public DateTimeOffset Now {
		get;
		set;
	} = new(2026, 12, 19, 0, 0, 0, TimeSpan.Zero);

	/// <summary>
	/// 経過時間を測るための値の、1 秒あたりの数（<see cref="Now"/> と同じ 100 ナノ秒単位）
	/// </summary>
	public override long TimestampFrequency {
		get {
			return TimeSpan.TicksPerSecond;
		}
	}

	/// <inheritdoc />
	public override DateTimeOffset GetUtcNow() {
		return this.Now;
	}

	/// <summary>
	/// 経過時間を測るための値を取得します。<see cref="Now"/> を進めた分だけ進みます。
	/// </summary>
	/// <returns>現在時刻の値</returns>
	public override long GetTimestamp() {
		return this.Now.UtcTicks;
	}
}