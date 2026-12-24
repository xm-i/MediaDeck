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

	/// <inheritdoc />
	public override DateTimeOffset GetUtcNow() {
		return this.Now;
	}
}