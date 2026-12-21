namespace MediaDeck.Composition.Utils;

/// <summary>
/// 設定に保存された FFmpeg フォルダパスから、実際に使うフォルダを決めるヘルパー。
/// </summary>
/// <remarks>
/// 設定が空欄のときはアプリに付属の FFmpeg（実行フォルダ配下の Assets）を使う。
/// 指定したフォルダに必要なファイル（ffmpeg.exe・ffprobe.exe・各 DLL）がそろっていない場合も付属の FFmpeg へ切り替え、
/// アプリのフォルダを移動したあとでも動画を扱えるようにする。
/// </remarks>
public static class FFMpegFolderPathResolver {
	/// <summary>
	/// FFmpeg フォルダに必要な実行ファイル。FFMpegCore がサムネイル作成や動画情報の取得に使う。
	/// </summary>
	private static readonly string[] RequiredExecutables = ["ffmpeg.exe", "ffprobe.exe"];

	/// <summary>
	/// FFmpeg フォルダに必要なライブラリ名（バージョン番号より前の部分）。動画プレイヤー（Flyleaf）が読み込む。
	/// </summary>
	private static readonly string[] RequiredLibraryNames = ["avcodec", "avdevice", "avfilter", "avformat", "avutil", "swresample", "swscale"];

	/// <summary>
	/// パスの区切り文字。設定ファイルを手で書き換えた場合も考え、\ と / の両方を扱う。
	/// </summary>
	private static readonly char[] Separators = ['\\', '/'];

	/// <summary>
	/// アプリに付属の FFmpeg が置かれているフォルダ（実行フォルダ配下の Assets）を取得します。
	/// </summary>
	public static string DefaultFolderPath {
		get {
			return Path.Combine(AppContext.BaseDirectory, "Assets");
		}
	}

	/// <summary>
	/// 設定値から実際に使う FFmpeg フォルダを決めます。
	/// </summary>
	/// <param name="configuredPath">設定に保存されたフォルダパス。空欄は既定（付属の FFmpeg）を表す。</param>
	/// <returns>使うフォルダと、指定したフォルダが使えずに既定へ切り替えたかどうか。</returns>
	public static FFMpegFolderResolution Resolve(string? configuredPath) {
		return Resolve(configuredPath, DefaultFolderPath, ContainsFFMpeg);
	}

	/// <summary>
	/// 指定したフォルダに足りない FFmpeg のファイルを調べます。
	/// </summary>
	/// <param name="folderPath">確認するフォルダパス。</param>
	/// <returns>足りないファイル名の一覧。そろっている場合は空。</returns>
	public static IReadOnlyList<string> GetMissingFiles(string folderPath) {
		return GetMissingFiles(folderPath, DefaultFolderPath);
	}

	/// <summary>
	/// 指定したフォルダに足りない FFmpeg のファイルを調べます。
	/// </summary>
	/// <remarks>
	/// 動画プレイヤーは決まったバージョンの DLL しか読み込めないため、付属のフォルダに DLL があれば同じファイル名（同じバージョン）を求める。
	/// 付属のフォルダに無い場合は、名前が合う DLL（例: avcodec-*.dll）があればよいとする。
	/// </remarks>
	/// <param name="folderPath">確認するフォルダパス。</param>
	/// <param name="defaultFolderPath">付属の FFmpeg のフォルダパス。DLL のバージョンの基準にする。</param>
	/// <returns>足りないファイル名の一覧。そろっている場合は空。</returns>
	public static IReadOnlyList<string> GetMissingFiles(string folderPath, string defaultFolderPath) {
		var existing = ListFileNames(folderPath);
		var bundled = PathEquals(folderPath, defaultFolderPath) ? existing : ListFileNames(defaultFolderPath);
		var missing = new List<string>();

		foreach (var executable in RequiredExecutables) {
			if (!existing.Contains(executable)) {
				missing.Add(executable);
			}
		}

		foreach (var library in RequiredLibraryNames) {
			var expected = FindLibrary(bundled, library);
			if (expected != null) {
				if (!existing.Contains(expected)) {
					missing.Add(expected);
				}
			} else if (FindLibrary(existing, library) == null) {
				missing.Add($"{library}-*.dll");
			}
		}

		return missing;
	}

	/// <summary>
	/// 設定値から実際に使う FFmpeg フォルダを決めます。
	/// </summary>
	/// <param name="configuredPath">設定に保存されたフォルダパス。空欄は既定（付属の FFmpeg）を表す。</param>
	/// <param name="defaultFolderPath">既定のフォルダパス。</param>
	/// <param name="containsFFMpeg">フォルダに FFmpeg があるかどうかを判定する関数。</param>
	/// <returns>使うフォルダと、指定したフォルダが使えずに既定へ切り替えたかどうか。</returns>
	public static FFMpegFolderResolution Resolve(string? configuredPath, string defaultFolderPath, Func<string, bool> containsFFMpeg) {
		if (string.IsNullOrWhiteSpace(configuredPath)) {
			return new(defaultFolderPath, false);
		}

		if (containsFFMpeg(configuredPath)) {
			return new(configuredPath, false);
		}

		return new(defaultFolderPath, true);
	}

	/// <summary>
	/// 古いバージョンが自動で保存した既定値を、空欄（既定を使う）へ戻すべきかどうかを判定します。
	/// </summary>
	/// <remarks>
	/// 以前は既定値として初回起動時の実行フォルダ配下の Assets の絶対パスを保存していたため、アプリのフォルダを移動したり
	/// Microsoft Store 版を更新したり（バージョンごとにインストール先が変わる）すると FFmpeg を見つけられなくなっていた。
	/// 現在の既定のフォルダと同じパス、または FFmpeg が無い「Assets」という名前のフォルダは、この自動保存された値とみなす。
	/// </remarks>
	/// <param name="configuredPath">設定に保存されたフォルダパス。</param>
	/// <param name="defaultFolderPath">現在の既定のフォルダパス。</param>
	/// <param name="containsFFMpeg">フォルダに FFmpeg があるかどうかを判定する関数。</param>
	/// <returns>空欄へ戻すべき場合は true。</returns>
	public static bool IsLegacyDefaultPath(string? configuredPath, string defaultFolderPath, Func<string, bool> containsFFMpeg) {
		if (string.IsNullOrWhiteSpace(configuredPath)) {
			return false;
		}

		if (PathEquals(configuredPath, defaultFolderPath)) {
			return true;
		}

		var trimmed = TrimEndingSeparators(configuredPath);
		var folderName = trimmed[(trimmed.LastIndexOfAny(Separators) + 1)..];
		return string.Equals(folderName, "Assets", StringComparison.OrdinalIgnoreCase) && !containsFFMpeg(configuredPath);
	}

	/// <summary>
	/// 古いバージョンが自動で保存した既定値を、空欄（既定を使う）へ戻すべきかどうかを判定します。
	/// </summary>
	/// <param name="configuredPath">設定に保存されたフォルダパス。</param>
	/// <returns>空欄へ戻すべき場合は true。</returns>
	public static bool IsLegacyDefaultPath(string? configuredPath) {
		return IsLegacyDefaultPath(configuredPath, DefaultFolderPath, ContainsFFMpeg);
	}

	/// <summary>
	/// 指定したフォルダに FFmpeg に必要なファイルがそろっているかどうかを判定します。
	/// </summary>
	/// <param name="folderPath">確認するフォルダパス。</param>
	/// <returns>そろっている場合は true。</returns>
	public static bool ContainsFFMpeg(string folderPath) {
		return GetMissingFiles(folderPath).Count == 0;
	}

	/// <summary>
	/// フォルダ直下のファイル名を取得します。フォルダが無い・読めない・パスが不正な場合は空を返します。
	/// </summary>
	/// <param name="folderPath">対象のフォルダパス。</param>
	/// <returns>ファイル名の集合（大文字・小文字を区別しない）。</returns>
	private static HashSet<string> ListFileNames(string folderPath) {
		var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
		try {
			if (!Directory.Exists(folderPath)) {
				return names;
			}
			foreach (var file in Directory.EnumerateFiles(folderPath)) {
				names.Add(Path.GetFileName(file));
			}
		} catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException) {
			// 読めないフォルダは FFmpeg が無いものとして扱い、付属の FFmpeg へ切り替える
			names.Clear();
		}
		return names;
	}

	/// <summary>
	/// ファイル名の集合から、指定したライブラリの DLL（例: avcodec-63.dll）を探します。
	/// </summary>
	/// <param name="fileNames">探すファイル名の集合。</param>
	/// <param name="library">ライブラリ名（バージョン番号より前の部分）。</param>
	/// <returns>見つかったファイル名。無い場合は null。</returns>
	private static string? FindLibrary(HashSet<string> fileNames, string library) {
		var prefix = library + "-";
		return fileNames
			.Where(x => x.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)
				&& x.EndsWith(".dll", StringComparison.OrdinalIgnoreCase)
				&& x.Length > prefix.Length + 4
				&& x[prefix.Length..^4].All(char.IsAsciiDigit))
			.Order(StringComparer.OrdinalIgnoreCase)
			.FirstOrDefault();
	}

	/// <summary>
	/// 末尾の区切り文字と大文字・小文字の違いを無視して 2 つのフォルダパスを比べます。
	/// </summary>
	/// <param name="left">比べるパス。</param>
	/// <param name="right">比べるパス。</param>
	/// <returns>同じフォルダを指す場合は true。</returns>
	private static bool PathEquals(string left, string right) {
		return string.Equals(TrimEndingSeparators(left), TrimEndingSeparators(right), StringComparison.OrdinalIgnoreCase);
	}

	/// <summary>
	/// パス末尾の区切り文字（\ と /）を取り除きます。
	/// </summary>
	/// <param name="path">対象のパス。</param>
	/// <returns>末尾の区切り文字を除いたパス。</returns>
	private static string TrimEndingSeparators(string path) {
		return path.TrimEnd(Separators);
	}
}