namespace MediaDeck.Composition.Startup;

/// <summary>
/// Velopack（ポータブル版）で配置したアプリの配置先を扱います。
/// </summary>
public static class VelopackInstallLocation {
	/// <summary>
	/// Velopack がルートフォルダーに置く更新プログラムのファイル名
	/// </summary>
	private const string UpdaterFileName = "Update.exe";

	/// <summary>
	/// アプリの実行フォルダーから、Velopack のルートフォルダーを取得します。
	/// </summary>
	/// <param name="baseDirectory">アプリの実行フォルダー（{ルート}\current）</param>
	/// <returns>Velopack のルートフォルダー</returns>
	public static string GetRootDirectory(string baseDirectory) {
		// Velopack は {ルート}\current にアプリを置き、更新時にルート直下でフォルダーを入れ替える
		var currentDirectory = Path.TrimEndingDirectorySeparator(baseDirectory);
		return Path.GetDirectoryName(currentDirectory) ?? currentDirectory;
	}

	/// <summary>
	/// アプリの実行フォルダーの中を指すデータの保存先を、更新しても消えないルートフォルダーの下に置き換えます。
	/// </summary>
	/// <remarks>
	/// 実行フォルダー（{ルート}\current）は更新のたびに丸ごと入れ替わるため、中に置いたデータは消えてしまう。
	/// ルートの exe から起動すると作業フォルダーが実行フォルダーになり、相対パスの指定（<c>--base data</c> など）は必ずこの中を指す。
	/// </remarks>
	/// <param name="baseDirectory">アプリの実行フォルダー</param>
	/// <param name="dataDirectory">データの保存先の絶対パス</param>
	/// <returns>実行フォルダーの中を指す場合は、ルートフォルダーを基準にした同じ相対位置のパス。それ以外と、Velopack の配置でない場合は元のパス</returns>
	public static string KeepOutOfAppDirectory(string baseDirectory, string dataDirectory) {
		var rootDirectory = GetRootDirectory(baseDirectory);
		if (!File.Exists(Path.Combine(rootDirectory, UpdaterFileName))) {
			return dataDirectory;
		}

		var relativePath = Path.GetRelativePath(baseDirectory, dataDirectory);
		var isOutside = Path.IsPathRooted(relativePath)
			|| (relativePath == "..")
			|| relativePath.StartsWith($"..{Path.DirectorySeparatorChar}", StringComparison.Ordinal);
		return isOutside ? dataDirectory : Path.GetFullPath(relativePath, rootDirectory);
	}

	/// <summary>
	/// Velopack のルートフォルダーに書き込めることを確認します。
	/// </summary>
	/// <param name="baseDirectory">アプリの実行フォルダー（{ルート}\current）</param>
	/// <exception cref="UnauthorizedAccessException">ルートフォルダーに書き込めない場合</exception>
	public static void EnsureWritable(string baseDirectory) {
		var rootDirectory = GetRootDirectory(baseDirectory);
		var probePath = Path.Combine(rootDirectory, $".write-test-{Guid.NewGuid():N}.tmp");
		try {
			using (File.Create(probePath, 1, FileOptions.DeleteOnClose)) {
			}
		} catch (Exception ex) when (ex is UnauthorizedAccessException or IOException) {
			throw new UnauthorizedAccessException($"The install location is not writable: {rootDirectory}", ex);
		}
	}
}