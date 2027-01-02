namespace MediaDeck.Composition.Constants;

/// <summary>
/// アプリケーションで使用する各種ファイル・ディレクトリパスの定数および解決ロジックを提供します。
/// </summary>
public static class FilePathConstants {
	private static string? _baseDirectory;

	/// <summary>
	/// 起動オプションで指定がないときの、アプリケーションデータ保存先のベースディレクトリを取得します。
	/// </summary>
	public static string DefaultBaseDirectory {
		get;
	} = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "MediaDeck");

	/// <summary>
	/// アプリケーションデータ保存先のベースディレクトリを取得します。
	/// </summary>
	public static string BaseDirectory {
		get {
			return _baseDirectory ?? DefaultBaseDirectory;
		}
	}

	/// <summary>
	/// 大きいサムネイルを保存するサブフォルダ名。
	/// </summary>
	public const string LargeThumbnailFolderName = "large";

	/// <summary>
	/// サムネイルに指定された元の画像を残すフォルダ名。作り直せるサムネイルと違って失うと戻せないため、サムネイルのフォルダとは分ける。
	/// </summary>
	public const string ThumbnailSourceFolderName = "thumbnail-sources";

	/// <summary>
	/// サムネイル生成失敗時に表示する代替画像ファイルパスを取得します。
	/// </summary>
	public static string NoThumbnailFilePath {
		get;
	} = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Assets", "thumbnail_creation_failed.png");

	/// <summary>
	/// まだ中身を読み込んでいないファイルに、サムネイルの代わりに表示する画像ファイルパスを取得します。
	/// </summary>
	public static string NotReadThumbnailFilePath {
		get;
	} = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Assets", "thumbnail_not_read.png");

	/// <summary>
	/// 状態ファイルのパスを取得します。
	/// </summary>
	public static string StateFilePath {
		get {
			return Path.Combine(BaseDirectory, "MediaDeck.states");
		}
	}

	/// <summary>
	/// 設定ファイルのパスを取得します。
	/// </summary>
	public static string ConfigFilePath {
		get {
			return Path.Combine(BaseDirectory, "MediaDeck.config");
		}
	}

	/// <summary>
	/// サムネイル保存先ディレクトリのパスを取得します。
	/// </summary>
	public static string ThumbnailDirectoryPath {
		get {
			return Path.Combine(BaseDirectory, "thumbs");
		}
	}

	/// <summary>
	/// データベースファイルのパスを取得します。
	/// </summary>
	public static string DatabaseFilePath {
		get {
			return Path.Combine(BaseDirectory, "pix.db");
		}
	}

	/// <summary>
	/// オフライン逆ジオコーディング用データベースファイルのパスを取得します。
	/// </summary>
	public static string GeocodingDatabaseFilePath {
		get {
			return Path.Combine(BaseDirectory, "geocoding.db");
		}
	}

	/// <summary>
	/// アプリケーションデータ保存先のベースディレクトリを上書き設定します。
	/// </summary>
	/// <param name="baseDirectory">上書きするベースディレクトリパス。</param>
	public static void OverrideBaseDirectory(string? baseDirectory) {
		if (string.IsNullOrWhiteSpace(baseDirectory)) {
			throw new ArgumentException("Base directory must not be empty or whitespace.", nameof(baseDirectory));
		}

		_baseDirectory = baseDirectory;
	}
}