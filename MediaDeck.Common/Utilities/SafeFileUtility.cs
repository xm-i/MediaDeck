using System.Text;

namespace MediaDeck.Common.Utilities;

/// <summary>
/// 設定ファイルなど、壊れると困るファイルを安全に読み書きするためのユーティリティです。
/// </summary>
public static class SafeFileUtility {
	/// <summary>
	/// 書き込みに使用するエンコーディング（BOM なし UTF-8）。<see cref="File.WriteAllText(string, string?)"/> の既定と同じです。
	/// </summary>
	private static readonly UTF8Encoding Utf8WithoutBom = new(encoderShouldEmitUTF8Identifier: false);

	/// <summary>
	/// 同じディレクトリの一時ファイルへ書き込んでから置き換えることで、テキストをアトミックに保存します。
	/// 書き込み中にプロセスが終了しても、既存ファイルが途中まで書かれた状態で残ることはありません。
	/// </summary>
	/// <param name="path">保存先のファイルパス。</param>
	/// <param name="contents">保存する内容。</param>
	public static void WriteAllTextAtomic(string path, string contents) {
		var fullPath = Path.GetFullPath(path);
		var directory = Path.GetDirectoryName(fullPath) ?? throw new ArgumentException("保存先のディレクトリを特定できません。", nameof(path));
		Directory.CreateDirectory(directory);

		var tempPath = Path.Combine(directory, $"{Path.GetFileName(fullPath)}.{Guid.NewGuid():N}.tmp");
		try {
			using (var stream = new FileStream(tempPath, FileMode.CreateNew, FileAccess.Write, FileShare.None)) {
				using var writer = new StreamWriter(stream, Utf8WithoutBom);
				writer.Write(contents);
				writer.Flush();
				stream.Flush(flushToDisk: true);
			}
			File.Move(tempPath, fullPath, overwrite: true);
		} finally {
			TryDelete(tempPath);
		}
	}

	/// <summary>
	/// 読み込めなかったファイルを、同じディレクトリに日時付きの別名でコピーして退避します。
	/// 退避後に既定値で上書き保存されても、元の内容を失わないようにするためのものです。
	/// </summary>
	/// <param name="path">退避するファイルのパス。</param>
	/// <param name="timestamp">退避ファイル名に付ける日時。</param>
	/// <returns>退避先のパス。ファイルが存在しない場合は <c>null</c>。</returns>
	public static string? BackupCorruptedFile(string path, DateTime timestamp) {
		if (!File.Exists(path)) {
			return null;
		}

		var backupPath = $"{path}.corrupted-{timestamp:yyyyMMdd-HHmmss}";
		var suffix = 1;
		while (File.Exists(backupPath)) {
			backupPath = $"{path}.corrupted-{timestamp:yyyyMMdd-HHmmss}-{suffix++}";
		}
		File.Copy(path, backupPath);
		return backupPath;
	}

	/// <summary>
	/// ファイルが存在すれば削除します。削除に失敗しても例外は送出しません。
	/// </summary>
	/// <param name="path">削除するファイルのパス。</param>
	private static void TryDelete(string path) {
		try {
			if (File.Exists(path)) {
				File.Delete(path);
			}
		} catch (IOException) {
			// 一時ファイルの削除失敗は保存結果に影響しないため無視する
		} catch (UnauthorizedAccessException) {
			// 同上
		}
	}
}