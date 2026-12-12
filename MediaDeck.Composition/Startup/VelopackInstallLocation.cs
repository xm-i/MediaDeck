namespace MediaDeck.Composition.Startup;

/// <summary>
/// Velopack（ポータブル版）で配置したアプリの配置先を扱います。
/// </summary>
public static class VelopackInstallLocation {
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