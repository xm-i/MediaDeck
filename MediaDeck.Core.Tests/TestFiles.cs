using System.Diagnostics;

namespace MediaDeck.Core.Tests;

/// <summary>
/// テストが自分で行う、ファイルとフォルダーの操作。
/// </summary>
/// <remarks>
/// Windows では、ウイルス対策ソフトや検索の索引などが、作ったばかりのファイルを一瞬開いていることがあり、その間は削除や移動ができません。
/// テストの準備と後片付けがそれで失敗しないよう、できるようになるまで試し直します。
/// </remarks>
internal static class TestFiles {
	/// <summary>
	/// フォルダーを、中身も含めて削除します。
	/// </summary>
	/// <param name="path">フォルダーのパス。</param>
	public static void DeleteDirectory(string path) {
		Retry(() => {
			Directory.Delete(path, true);
			return true;
		});
	}

	/// <summary>
	/// ファイルを削除します。ない場合は何もしません。
	/// </summary>
	/// <param name="path">ファイルのパス。</param>
	public static void Delete(string path) {
		Retry(() => {
			File.Delete(path);
			return true;
		});
	}

	/// <summary>
	/// ファイルを移動します。移動先にファイルがある場合は失敗します。
	/// </summary>
	/// <param name="sourcePath">移動元のパス。</param>
	/// <param name="destinationPath">移動先のパス。</param>
	public static void Move(string sourcePath, string destinationPath) {
		Retry(() => {
			File.Move(sourcePath, destinationPath);
			return true;
		});
	}

	/// <summary>
	/// フォルダーを移動します。中のファイルをほかのソフトが開いている間は移動できません。
	/// </summary>
	/// <param name="sourcePath">移動元のパス。</param>
	/// <param name="destinationPath">移動先のパス。</param>
	public static void MoveDirectory(string sourcePath, string destinationPath) {
		Retry(() => {
			Directory.Move(sourcePath, destinationPath);
			return true;
		});
	}

	/// <summary>
	/// ファイルを、ほかから開けないようにして開きます。
	/// </summary>
	/// <param name="path">ファイルのパス。</param>
	/// <param name="mode">開き方。中身を消してから書く場合は <see cref="FileMode.Create"/> を指定します。</param>
	/// <returns>読み書きできるストリーム。</returns>
	public static FileStream OpenExclusive(string path, FileMode mode = FileMode.Open) {
		return Retry(() => new FileStream(path, mode, FileAccess.ReadWrite, FileShare.None));
	}

	/// <summary>
	/// ほかのソフトがファイルを開いているために失敗した操作を、成功するまで試し直します。
	/// </summary>
	/// <typeparam name="T">操作の結果の型。</typeparam>
	/// <param name="action">操作。</param>
	/// <returns>操作の結果。</returns>
	private static T Retry<T>(Func<T> action) {
		var stopwatch = Stopwatch.StartNew();
		while (true) {
			try {
				return action();
			} catch (Exception ex) when (ex is (IOException or UnauthorizedAccessException) and not (FileNotFoundException or DirectoryNotFoundException) && stopwatch.Elapsed < TestTimeouts.Wait) {
				Thread.Sleep(20);
			}
		}
	}
}