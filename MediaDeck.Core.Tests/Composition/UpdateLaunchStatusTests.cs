using MediaDeck.Composition.Objects;
using Shouldly;

namespace MediaDeck.Core.Tests.Composition;

/// <summary>
/// <see cref="UpdateLaunchStatus"/> の前回の更新の結果の判定を検証するテストクラスです。
/// </summary>
public sealed class UpdateLaunchStatusTests {
	/// <summary>
	/// 更新プログラムからの再起動でも、適用待ちの更新が残っていれば適用できなかったと判定することを検証します。
	/// </summary>
	/// <param name="restartedVersionText">更新プログラムが再起動したアプリのバージョン。</param>
	/// <param name="pendingVersionText">適用待ちの更新のバージョン。</param>
	/// <param name="expectedAppliedVersionText">適用したと判定するバージョン。</param>
	/// <param name="expectedUnappliedVersionText">適用できなかったと判定するバージョン。</param>
	[Theory]
	[InlineData("1.3.0", null, "1.3.0", null)]
	[InlineData("1.2.0", "1.3.0", null, "1.3.0")]
	[InlineData(null, "1.3.0", null, "1.3.0")]
	[InlineData(null, null, null, null)]
	public void Resolve_TreatsPendingUpdateAsNotApplied(string? restartedVersionText, string? pendingVersionText, string? expectedAppliedVersionText, string? expectedUnappliedVersionText) {
		UpdateLaunchStatus.Resolve(restartedVersionText, pendingVersionText)
			.ShouldBe(new UpdateLaunchStatus(expectedAppliedVersionText, expectedUnappliedVersionText));
	}
}