using System.Security.Cryptography;
using MediaDeck.Common.Utilities;
using Shouldly;

namespace MediaDeck.Core.Tests.Common;

/// <summary>
/// <see cref="FileHashUtility.ComputeFullFileHash(string, CancellationToken)"/> の単体テスト。
/// </summary>
public sealed class FileHashUtilityFullHashTests : IDisposable {
	private readonly string _path = Path.Combine(Path.GetTempPath(), $"MediaDeck_FullHash_{Guid.NewGuid():N}.bin");

	/// <summary>
	/// 一時ファイルを削除します。
	/// </summary>
	public void Dispose() {
		TestFiles.Delete(this._path);
	}

	/// <summary>
	/// 読み取り単位をまたぐ大きさや空のファイルでも、ファイル全体の SHA256 と一致することを検証します。
	/// </summary>
	/// <param name="size">ファイルサイズ</param>
	[Theory]
	[InlineData(0)]
	[InlineData(1)]
	[InlineData(1024 * 1024)]
	[InlineData((1024 * 1024 * 2) + 123)]
	public void ComputeFullFileHash_MatchesWholeFileSha256(int size) {
		var bytes = new byte[size];
		new Random(1).NextBytes(bytes);
		File.WriteAllBytes(this._path, bytes);

		FileHashUtility.ComputeFullFileHash(this._path).ShouldBe(Convert.ToHexString(SHA256.HashData(bytes)));
	}

	/// <summary>
	/// キャンセル済みの場合は計算せずに中断することを検証します。
	/// </summary>
	[Fact]
	public void ComputeFullFileHash_WhenCanceled_Throws() {
		File.WriteAllBytes(this._path, [1]);

		Should.Throw<OperationCanceledException>(() => FileHashUtility.ComputeFullFileHash(this._path, new CancellationToken(true)));
	}
}