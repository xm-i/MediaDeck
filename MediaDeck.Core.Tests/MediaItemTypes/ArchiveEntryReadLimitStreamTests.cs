using MediaDeck.MediaItemTypes.Archive.Models;
using Shouldly;

namespace MediaDeck.Core.Tests.MediaItemTypes;

/// <summary>
/// <see cref="ArchiveEntryReadLimitStream"/> のテスト。
/// </summary>
public sealed class ArchiveEntryReadLimitStreamTests {
	/// <summary>
	/// 上限ちょうどまでは読み出せることを検証します。
	/// </summary>
	[Fact]
	public void CopyTo_WithinLimit_ReadsAll() {
		using var sut = new ArchiveEntryReadLimitStream(new MemoryStream(new byte[10]), 10, "page.jpg");
		using var output = new MemoryStream();

		sut.CopyTo(output);

		output.Length.ShouldBe(10);
	}

	/// <summary>
	/// 上限を超えて読み出すと例外になることを検証します（同期・非同期の両方）。
	/// </summary>
	[Fact]
	public async Task Copy_OverLimit_Throws() {
		using (var sut = new ArchiveEntryReadLimitStream(new MemoryStream(new byte[11]), 10, "bomb.jpg")) {
			Should.Throw<InvalidDataException>(() => sut.CopyTo(Stream.Null));
		}

		await using var asyncSut = new ArchiveEntryReadLimitStream(new MemoryStream(new byte[11]), 10, "bomb.jpg");
		await Should.ThrowAsync<InvalidDataException>(() => asyncSut.CopyToAsync(Stream.Null));
	}

	/// <summary>
	/// 破棄すると包んだストリームも破棄されることを検証します。
	/// </summary>
	[Fact]
	public void Dispose_DisposesInnerStream() {
		var inner = new MemoryStream(new byte[1]);
		var sut = new ArchiveEntryReadLimitStream(inner, 10, "page.jpg");

		sut.Dispose();

		inner.CanRead.ShouldBeFalse();
	}
}
