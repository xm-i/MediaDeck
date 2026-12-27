using System.Globalization;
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
	/// <see cref="ReadAllTextWithRetry"/> が読み込みを試す回数。
	/// </summary>
	private const int ReadAttemptCount = 10;

	/// <summary>
	/// <see cref="ReadAllTextWithRetry"/> が次に試すまで待つ時間。
	/// </summary>
	private static readonly TimeSpan ReadRetryDelay = TimeSpan.FromMilliseconds(200);

	/// <summary>
	/// <see cref="MoveWithRetry"/> と <see cref="MoveWithRetryAsync"/> が移動を試す回数。
	/// 設定の保存は UI スレッドで行うことがあるため、読み込みより短い 1 秒ほどであきらめる。
	/// </summary>
	private const int MoveAttemptCount = 20;

	/// <summary>
	/// <see cref="MoveWithRetry"/> と <see cref="MoveWithRetryAsync"/> が次に試すまで待つ時間。
	/// </summary>
	private static readonly TimeSpan MoveRetryDelay = TimeSpan.FromMilliseconds(50);

	/// <summary>
	/// テキストを読み込みます。ウイルス対策ソフトや同期ソフトなどがファイルを開いていて読めない場合は、
	/// すぐに閉じられることが多いため、2 秒ほどのあいだ間隔を空けて試し直します。
	/// </summary>
	/// <param name="path">読み込むファイルのパス。</param>
	/// <returns>ファイルの内容。</returns>
	/// <exception cref="IOException">試し直しても読み込めなかった場合。</exception>
	/// <exception cref="UnauthorizedAccessException">試し直しても読み込みを許可されなかった場合。</exception>
	public static string ReadAllTextWithRetry(string path) {
		for (var attempt = 1; ; attempt++) {
			try {
				return File.ReadAllText(path);
			} catch (Exception ex) when (ex is IOException or UnauthorizedAccessException && attempt < ReadAttemptCount) {
				Thread.Sleep(ReadRetryDelay);
			}
		}
	}

	/// <summary>
	/// ファイルを移動します。ウイルス対策ソフトや同期ソフトなどが移動元か移動先のファイルを開いていて移動できない場合は、
	/// すぐに閉じられることが多いため、1 秒ほどのあいだ間隔を空けて試し直します。
	/// </summary>
	/// <param name="sourcePath">移動元のファイルパス。</param>
	/// <param name="destinationPath">移動先のファイルパス。</param>
	/// <param name="overwrite">移動先にファイルがある場合に置き換えるかどうか。</param>
	/// <exception cref="IOException">試し直しても移動できなかった場合。</exception>
	/// <exception cref="UnauthorizedAccessException">試し直しても移動を許可されなかった場合。</exception>
	public static void MoveWithRetry(string sourcePath, string destinationPath, bool overwrite = false) {
		for (var attempt = 1; ; attempt++) {
			try {
				File.Move(sourcePath, destinationPath, overwrite);
				return;
			} catch (Exception ex) when (attempt < MoveAttemptCount && CanRetryMove(ex, destinationPath, overwrite)) {
				Thread.Sleep(MoveRetryDelay);
			}
		}
	}

	/// <summary>
	/// <see cref="MoveWithRetry"/> の非同期版です。
	/// </summary>
	/// <param name="sourcePath">移動元のファイルパス。</param>
	/// <param name="destinationPath">移動先のファイルパス。</param>
	/// <param name="overwrite">移動先にファイルがある場合に置き換えるかどうか。</param>
	/// <param name="cancellationToken">キャンセルトークン。</param>
	/// <returns>移動を表すタスク。</returns>
	/// <exception cref="IOException">試し直しても移動できなかった場合。</exception>
	/// <exception cref="UnauthorizedAccessException">試し直しても移動を許可されなかった場合。</exception>
	public static async Task MoveWithRetryAsync(string sourcePath, string destinationPath, bool overwrite = false, CancellationToken cancellationToken = default) {
		for (var attempt = 1; ; attempt++) {
			try {
				File.Move(sourcePath, destinationPath, overwrite);
				return;
			} catch (Exception ex) when (attempt < MoveAttemptCount && CanRetryMove(ex, destinationPath, overwrite)) {
				await Task.Delay(MoveRetryDelay, cancellationToken).ConfigureAwait(false);
			}
		}
	}

	/// <summary>
	/// 移動の失敗が、試し直せば成功する見込みのあるものかどうかを判定します。
	/// </summary>
	/// <param name="exception">発生した例外。</param>
	/// <param name="destinationPath">移動先のファイルパス。</param>
	/// <param name="overwrite">移動先にファイルがある場合に置き換えるかどうか。</param>
	/// <returns>試し直す場合は <c>true</c>。移動元がない場合や、移動先に置き換えられないものがある場合は <c>false</c>。</returns>
	private static bool CanRetryMove(Exception exception, string destinationPath, bool overwrite) {
		if (exception is FileNotFoundException or DirectoryNotFoundException || exception is not (IOException or UnauthorizedAccessException)) {
			return false;
		}
		var destination = new FileInfo(destinationPath);
		return !Directory.Exists(destinationPath) && (!destination.Exists || (overwrite && !destination.IsReadOnly));
	}

	/// <summary>
	/// 同じディレクトリの一時ファイルへ書き込んでから置き換えることで、テキストをアトミックに保存します。
	/// 書き込み中にプロセスが終了しても、既存ファイルが途中まで書かれた状態で残ることはありません。
	/// </summary>
	/// <param name="path">保存先のファイルパス。</param>
	/// <param name="contents">保存する内容。</param>
	public static void WriteAllTextAtomic(string path, string contents) {
		var (fullPath, tempPath) = PrepareTemporaryPath(path);
		try {
			using (var stream = new FileStream(tempPath, FileMode.CreateNew, FileAccess.Write, FileShare.None)) {
				using var writer = new StreamWriter(stream, Utf8WithoutBom);
				writer.Write(contents);
				writer.Flush();
				stream.Flush(flushToDisk: true);
			}
			MoveWithRetry(tempPath, fullPath, overwrite: true);
		} finally {
			TryDelete(tempPath);
		}
	}

	/// <summary>
	/// 同じディレクトリの一時ファイルへ書き込んでから置き換えることで、バイナリをアトミックに保存します。
	/// サムネイルのように数が多く再生成できるファイル向けのため、ディスクへの強制書き出しは行いません。
	/// </summary>
	/// <param name="path">保存先のファイルパス。</param>
	/// <param name="bytes">保存する内容。</param>
	public static void WriteAllBytesAtomic(string path, byte[] bytes) {
		var (fullPath, tempPath) = PrepareTemporaryPath(path);
		try {
			File.WriteAllBytes(tempPath, bytes);
			MoveWithRetry(tempPath, fullPath, overwrite: true);
		} finally {
			TryDelete(tempPath);
		}
	}

	/// <summary>
	/// <see cref="WriteAllBytesAtomic(string, byte[])"/> の非同期版です。キャンセルされた場合は保存先のファイルを変更しません。
	/// </summary>
	/// <param name="path">保存先のファイルパス。</param>
	/// <param name="bytes">保存する内容。</param>
	/// <param name="cancellationToken">キャンセルトークン。</param>
	/// <returns>保存処理を表すタスク。</returns>
	public static async Task WriteAllBytesAtomicAsync(string path, byte[] bytes, CancellationToken cancellationToken = default) {
		var (fullPath, tempPath) = PrepareTemporaryPath(path);
		try {
			await File.WriteAllBytesAsync(tempPath, bytes, cancellationToken).ConfigureAwait(false);
			await MoveWithRetryAsync(tempPath, fullPath, overwrite: true, cancellationToken).ConfigureAwait(false);
		} finally {
			TryDelete(tempPath);
		}
	}

	/// <summary>
	/// 同じディレクトリの一時ファイルへコピーしてから置き換えることで、ファイルをアトミックにコピーします。
	/// </summary>
	/// <param name="sourcePath">コピー元のファイルパス。</param>
	/// <param name="path">コピー先のファイルパス。既に存在する場合は置き換えます。</param>
	public static void CopyAtomic(string sourcePath, string path) {
		var (fullPath, tempPath) = PrepareTemporaryPath(path);
		try {
			File.Copy(sourcePath, tempPath);
			MoveWithRetry(tempPath, fullPath, overwrite: true);
		} finally {
			TryDelete(tempPath);
		}
	}

	/// <summary>
	/// 保存先のディレクトリを作成し、同じディレクトリに置く一時ファイルのパスを決めます。
	/// </summary>
	/// <param name="path">保存先のファイルパス。</param>
	/// <returns>保存先のフルパスと、一時ファイルのパス。</returns>
	private static (string FullPath, string TempPath) PrepareTemporaryPath(string path) {
		var fullPath = Path.GetFullPath(path);
		var directory = Path.GetDirectoryName(fullPath) ?? throw new ArgumentException("The destination directory cannot be determined.", nameof(path));
		Directory.CreateDirectory(directory);
		return (fullPath, Path.Combine(directory, $"{Path.GetFileName(fullPath)}.{Guid.NewGuid():N}.tmp"));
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

		// 地域の設定によっては西暦と違う暦になるため、地域の設定に関係なく書式化する
		var basePath = string.Create(CultureInfo.InvariantCulture, $"{path}.corrupted-{timestamp:yyyyMMdd-HHmmss}");
		var backupPath = basePath;
		var suffix = 1;
		while (File.Exists(backupPath)) {
			backupPath = string.Create(CultureInfo.InvariantCulture, $"{basePath}-{suffix++}");
		}
		// 途中で失敗したときに、書きかけの退避ファイルを残さない
		CopyAtomic(path, backupPath);
		return backupPath;
	}

	/// <summary>
	/// ファイルが存在すれば削除します。削除に失敗しても例外は送出しません。
	/// 一時ファイルの後始末のように、削除できなくても、それまでの処理の結果を変えたくない場合に使います。
	/// </summary>
	/// <param name="path">削除するファイルのパス。</param>
	public static void TryDelete(string path) {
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