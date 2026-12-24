using MediaDeck.Common.Utilities;
using Shouldly;

namespace MediaDeck.Core.Tests.Common;

/// <summary>
/// <see cref="SafeFileUtility"/> の単体テスト。
/// </summary>
public sealed class SafeFileUtilityTests : IDisposable {
	private readonly string _tempDirectory;

	/// <summary>
	/// テストごとに一時ディレクトリを作成します。
	/// </summary>
	public SafeFileUtilityTests() {
		this._tempDirectory = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString());
		Directory.CreateDirectory(this._tempDirectory);
	}

	/// <summary>
	/// 一時ディレクトリを削除します。
	/// </summary>
	public void Dispose() {
		if (Directory.Exists(this._tempDirectory)) {
			Directory.Delete(this._tempDirectory, true);
		}
	}

	/// <summary>
	/// <see cref="SafeFileUtility.WriteAllTextAtomic(string, string)"/> が既存ファイルを置き換え、一時ファイルを残さないことを検証します。
	/// </summary>
	[Fact]
	public void WriteAllTextAtomic_ReplacesExistingFileAndLeavesNoTempFile() {
		var path = Path.Combine(this._tempDirectory, "MediaDeck.config");
		File.WriteAllText(path, "old");

		SafeFileUtility.WriteAllTextAtomic(path, "新しい内容");

		File.ReadAllText(path).ShouldBe("新しい内容");
		var files = Directory.GetFiles(this._tempDirectory);
		files.Length.ShouldBe(1);
		files[0].ShouldBe(path);
	}

	/// <summary>
	/// <see cref="SafeFileUtility.WriteAllTextAtomic(string, string)"/> が存在しないディレクトリを作成して保存し、BOM を付けないことを検証します。
	/// </summary>
	[Fact]
	public void WriteAllTextAtomic_CreatesDirectoryAndWritesUtf8WithoutBom() {
		var path = Path.Combine(this._tempDirectory, "sub", "state.json");

		SafeFileUtility.WriteAllTextAtomic(path, "{}");

		File.ReadAllBytes(path).ShouldBe("{}"u8.ToArray());
	}

	/// <summary>
	/// <see cref="SafeFileUtility.BackupCorruptedFile(string, DateTime)"/> が元ファイルを残したまま日時付きの別名へコピーし、
	/// 同じ日時で再度退避しても既存の退避ファイルを上書きしないことを検証します。
	/// </summary>
	[Fact]
	public void BackupCorruptedFile_CopiesWithTimestampAndDoesNotOverwriteExistingBackup() {
		var path = Path.Combine(this._tempDirectory, "MediaDeck.config");
		var timestamp = new DateTime(2026, 12, 11, 15, 30, 45);
		File.WriteAllText(path, "first");

		var first = SafeFileUtility.BackupCorruptedFile(path, timestamp);
		File.WriteAllText(path, "second");
		var second = SafeFileUtility.BackupCorruptedFile(path, timestamp);

		first.ShouldBe($"{path}.corrupted-20261211-153045");
		second.ShouldNotBeNull();
		second.ShouldNotBe(first);
		File.ReadAllText(first!).ShouldBe("first");
		File.ReadAllText(second).ShouldBe("second");
		File.Exists(path).ShouldBeTrue();
	}

	/// <summary>
	/// <see cref="SafeFileUtility.BackupCorruptedFile(string, DateTime)"/> がファイルの存在しない場合に <c>null</c> を返すことを検証します。
	/// </summary>
	[Fact]
	public void BackupCorruptedFile_WhenFileDoesNotExist_ReturnsNull() {
		var path = Path.Combine(this._tempDirectory, "missing.config");

		SafeFileUtility.BackupCorruptedFile(path, DateTime.Now).ShouldBeNull();
	}

	/// <summary>
	/// バイナリのアトミック保存とコピーが既存ファイルを置き換え、一時ファイルを残さないことを検証します。
	/// </summary>
	[Fact]
	public async Task WriteAllBytesAtomicAndCopyAtomic_ReplaceExistingFileAndLeaveNoTempFile() {
		var path = Path.Combine(this._tempDirectory, "thumb.jpg");
		var copied = Path.Combine(this._tempDirectory, "copy.jpg");
		File.WriteAllBytes(path, [0]);
		File.WriteAllBytes(copied, [0]);

		SafeFileUtility.WriteAllBytesAtomic(path, [1]);
		File.ReadAllBytes(path).ShouldBe([1]);
		await SafeFileUtility.WriteAllBytesAtomicAsync(path, [1, 2, 3]);
		SafeFileUtility.CopyAtomic(path, copied);

		File.ReadAllBytes(path).ShouldBe([1, 2, 3]);
		File.ReadAllBytes(copied).ShouldBe([1, 2, 3]);
		Directory.GetFiles(this._tempDirectory).Length.ShouldBe(2);
	}

	/// <summary>
	/// バイナリのアトミック保存がキャンセルされた場合に、既存ファイルを変更せず一時ファイルも残さないことを検証します。
	/// </summary>
	[Fact]
	public async Task WriteAllBytesAtomicAsync_WhenCanceled_KeepsExistingFile() {
		var path = Path.Combine(this._tempDirectory, "thumb.jpg");
		File.WriteAllBytes(path, [9]);

		await Should.ThrowAsync<OperationCanceledException>(() =>
			SafeFileUtility.WriteAllBytesAtomicAsync(path, [1, 2, 3], new CancellationToken(true)));

		File.ReadAllBytes(path).ShouldBe([9]);
		Directory.GetFiles(this._tempDirectory).ShouldBe([path]);
	}
}