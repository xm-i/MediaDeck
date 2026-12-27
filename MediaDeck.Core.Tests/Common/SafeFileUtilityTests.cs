using System.Runtime.ExceptionServices;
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
			TestFiles.DeleteDirectory(this._tempDirectory);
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

	/// <summary>
	/// 地域の設定が西暦と違う暦を使う場合も、退避ファイルの名前の日付が西暦になることを検証します（#625）。
	/// </summary>
	[Fact]
	public void BackupCorruptedFile_WhenCultureUsesAnotherCalendar_UsesGregorianDate() {
		using var _ = new TestCultureScope("th-TH");
		var path = Path.Combine(this._tempDirectory, "MediaDeck.config");
		File.WriteAllText(path, "broken");

		SafeFileUtility.BackupCorruptedFile(path, new DateTime(2026, 12, 11, 15, 30, 45)).ShouldBe($"{path}.corrupted-20261211-153045");
	}

	/// <summary>
	/// 保存先をほかのソフトが開いていて 1 回目に置き換えられなくても、閉じられたあとで置き換えられることを検証します（#625）。
	/// Linux では、開いているファイルも置き換えられるため、Windows でだけ確かめます。
	/// </summary>
	/// <param name="name">保存する処理の名前。</param>
	/// <param name="save">保存する処理。</param>
	[Theory]
	[MemberData(nameof(AtomicSaves))]
	public async Task AtomicSave_WhenDestinationIsBrieflyOpen_ReplacesAfterItIsClosed(string name, Func<string, Task> save) {
		if (!OperatingSystem.IsWindows()) {
			return;
		}
		var path = Path.Combine(this._tempDirectory, $"{name}.config");
		File.WriteAllText(path, "old");
		using var opened = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
		// 非同期の保存は途中でスレッドが変わるため、スレッドではなく、処理の流れに付けた印で、ほかのテストの例外と見分ける
		var isSaving = new AsyncLocal<bool> { Value = true };
		var isReleased = false;
		void ReleaseOnFailure(object? sender, FirstChanceExceptionEventArgs e) {
			if (e.Exception is IOException or UnauthorizedAccessException && isSaving.Value) {
				isReleased = true;
				opened.Dispose();
			}
		}
		AppDomain.CurrentDomain.FirstChanceException += ReleaseOnFailure;
		try {
			await save(path);
		} finally {
			AppDomain.CurrentDomain.FirstChanceException -= ReleaseOnFailure;
		}

		isReleased.ShouldBeTrue();
		File.ReadAllText(path).ShouldBe("new");
		Directory.GetFiles(this._tempDirectory).ShouldBe([path]);
	}

	/// <summary>
	/// 「new」という内容で保存する、アトミックな保存の一覧。
	/// </summary>
	public static TheoryData<string, Func<string, Task>> AtomicSaves {
		get {
			return new() {
				{
					"text", path => {
						SafeFileUtility.WriteAllTextAtomic(path, "new");
						return Task.CompletedTask;
					}
				},
				{ "bytes", path => SafeFileUtility.WriteAllBytesAtomicAsync(path, "new"u8.ToArray()) },
			};
		}
	}

	/// <summary>
	/// 削除できないファイルや、ないファイルを指定しても、例外を送出しないことを検証します。
	/// Linux では、開いているファイルも削除できます。
	/// </summary>
	[Fact]
	public void TryDelete_WhenFileIsOpenOrMissing_DoesNotThrow() {
		var path = Path.Combine(this._tempDirectory, "open.tmp");
		File.WriteAllText(path, "content");
		using (new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read)) {
			SafeFileUtility.TryDelete(path);

			File.Exists(path).ShouldBe(OperatingSystem.IsWindows());
		}

		SafeFileUtility.TryDelete(Path.Combine(this._tempDirectory, "missing.tmp"));
	}

	/// <summary>
	/// 待っても成功しない移動は、元の例外のまま失敗し、ファイルを変えないことを検証します。
	/// </summary>
	[Fact]
	public async Task MoveWithRetry_WhenMoveCanNeverSucceed_ThrowsAndKeepsFiles() {
		var source = Path.Combine(this._tempDirectory, "source.txt");
		var existing = Path.Combine(this._tempDirectory, "existing.txt");
		var directory = Path.Combine(this._tempDirectory, "directory");
		File.WriteAllText(source, "source");
		File.WriteAllText(existing, "existing");
		Directory.CreateDirectory(directory);

		Should.Throw<FileNotFoundException>(() => SafeFileUtility.MoveWithRetry(Path.Combine(this._tempDirectory, "missing.txt"), existing, overwrite: true));
		Should.Throw<IOException>(() => SafeFileUtility.MoveWithRetry(source, existing));
		await Should.ThrowAsync<IOException>(() => SafeFileUtility.MoveWithRetryAsync(source, existing));
		await Should.ThrowAsync<Exception>(() => SafeFileUtility.MoveWithRetryAsync(source, directory, overwrite: true));

		File.ReadAllText(source).ShouldBe("source");
		File.ReadAllText(existing).ShouldBe("existing");
	}
}