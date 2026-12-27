using MediaDeck.Core.Models.Repositories;
using Shouldly;

namespace MediaDeck.Core.Tests.Models.Repositories;

/// <summary>
/// <see cref="AlbumRenameGate"/> の単体テスト。
/// </summary>
public sealed class AlbumRenameGateTests {
	/// <summary>
	/// リネームがなければ待たず、待ったあとにリネームが始まると、版が古いと判定されることを検証します。
	/// </summary>
	[Fact]
	public async Task IsCurrent_AfterRenameBegins_ReturnsFalse() {
		using var sut = new AlbumRenameGate();
		var version = await sut.WaitForIdleAsync();
		sut.IsCurrent(version).ShouldBeTrue();

		using (sut.BeginRename()) {
			sut.IsCurrent(version).ShouldBeFalse();
		}

		sut.IsCurrent(version).ShouldBeFalse();
		sut.IsCurrent(await sut.WaitForIdleAsync()).ShouldBeTrue();
	}

	/// <summary>
	/// 重なったリネームがすべて終わるまで待つことを検証します。
	/// </summary>
	[Fact]
	public async Task WaitForIdleAsync_OverlappingRenames_WaitsForAll() {
		using var sut = new AlbumRenameGate();
		var first = sut.BeginRename();
		var second = sut.BeginRename();
		var wait = sut.WaitForIdleAsync();

		first.Dispose();
		wait.IsCompleted.ShouldBeFalse();
		second.Dispose();

		sut.IsCurrent(await wait).ShouldBeTrue();
	}

	/// <summary>
	/// リネームを待っている間にキャンセルできることを検証します。
	/// </summary>
	[Fact]
	public async Task WaitForIdleAsync_CanceledWhileRenaming_Throws() {
		using var sut = new AlbumRenameGate();
		using var rename = sut.BeginRename();
		using var cts = new CancellationTokenSource();
		var wait = sut.WaitForIdleAsync(cts.Token);

		await cts.CancelAsync();

		await Should.ThrowAsync<OperationCanceledException>(() => wait);
	}
}