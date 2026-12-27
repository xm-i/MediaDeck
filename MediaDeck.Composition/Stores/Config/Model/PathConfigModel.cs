using GenJsonConfig.Attributes;
using MediaDeck.Composition.Constants;

namespace MediaDeck.Composition.Stores.Config.Model;

[Inject(InjectServiceLifetime.Singleton)]
[GenerateJsonConfigDto]
public class PathConfigModel {
	/// <summary>
	/// 既定のサムネイルフォルダの名前。
	/// </summary>
	private static readonly string ThumbnailFolderName = Path.GetFileName(FilePathConstants.ThumbnailDirectoryPath);

	/// <summary>
	/// 既定の一時フォルダの名前。
	/// </summary>
	private const string TemporaryFolderName = "temp";

	/// <summary>
	/// サムネイルフォルダパス
	/// </summary>
	public ReactiveProperty<string> ThumbnailFolderPath {
		get;
	} = new(FilePathConstants.ThumbnailDirectoryPath);

	/// <summary>
	/// 一時フォルダパス
	/// </summary>

	public ReactiveProperty<string> TemporaryFolderPath {
		get;
	} = new(Path.Combine(FilePathConstants.BaseDirectory, TemporaryFolderName));

	/// <summary>
	/// FFMpegフォルダパス。空欄のときはアプリに付属の FFmpeg を使う。
	/// </summary>
	/// <remarks>実際に使うフォルダは <see cref="Utils.FFMpegFolderPathResolver"/> で決める。</remarks>
	public ReactiveProperty<string> FFMpegFolderPath {
		get;
	} = new(string.Empty);

	/// <summary>
	/// データの保存先が変わったあとも、前の保存先にあるサムネイルを使い続けることを、利用者が選んだかどうか。
	/// </summary>
	public ReactiveProperty<bool> KeepsPreviousThumbnails {
		get;
	} = new(false);

	/// <summary>
	/// サムネイルのフォルダが、今とは違うデータの保存先を指したままになっている場合に、その保存先を取得します。
	/// </summary>
	/// <remarks>
	/// 既定値も絶対パスで保存されるため、データの保存先を移動したり、ドライブ文字が変わったりすると、元の場所を指したままになる。
	/// サムネイルと一時ファイルの両方が、同じフォルダの既定の名前を指している場合だけ、自動で保存された値とみなす。
	/// </remarks>
	/// <param name="baseDirectory">今のデータの保存先。</param>
	/// <returns>前のデータの保存先。今の保存先を指している場合と、利用者が指定したフォルダの場合は <c>null</c>。</returns>
	public string? GetPreviousBaseDirectory(string baseDirectory) {
		var savedBaseDirectory = GetParentIfNamed(this.ThumbnailFolderPath.Value, ThumbnailFolderName);
		if (savedBaseDirectory is null || PathEquals(savedBaseDirectory, baseDirectory)) {
			return null;
		}
		return this.KeepsPreviousThumbnails.Value || PathEquals(savedBaseDirectory, GetParentIfNamed(this.TemporaryFolderPath.Value, TemporaryFolderName))
			? savedBaseDirectory
			: null;
	}

	/// <summary>
	/// サムネイルのフォルダが、今のデータの保存先の既定を指しているかどうかを取得します。
	/// </summary>
	/// <param name="baseDirectory">今のデータの保存先。</param>
	/// <returns>既定を指している場合は <c>true</c>。</returns>
	public bool IsDefaultThumbnailFolder(string baseDirectory) {
		return PathEquals(GetDefaultThumbnailFolderPath(baseDirectory), this.ThumbnailFolderPath.Value);
	}

	/// <summary>
	/// 指定したデータの保存先にある、既定のサムネイルのフォルダのパスを取得します。
	/// </summary>
	/// <param name="baseDirectory">データの保存先。</param>
	/// <returns>サムネイルのフォルダのパス。</returns>
	public static string GetDefaultThumbnailFolderPath(string baseDirectory) {
		return Path.Combine(baseDirectory, ThumbnailFolderName);
	}

	/// <summary>
	/// サムネイルと一時ファイルのフォルダを、今のデータの保存先の既定に合わせます。
	/// </summary>
	/// <param name="baseDirectory">今のデータの保存先。</param>
	public void FollowBaseDirectory(string baseDirectory) {
		this.ThumbnailFolderPath.Value = GetDefaultThumbnailFolderPath(baseDirectory);
		this.TemporaryFolderPath.Value = Path.Combine(baseDirectory, TemporaryFolderName);
		this.KeepsPreviousThumbnails.Value = false;
	}

	/// <summary>
	/// サムネイルは前の保存先のものを使い続け、一時ファイルのフォルダだけを、今のデータの保存先の既定に合わせます。
	/// </summary>
	/// <param name="baseDirectory">今のデータの保存先。</param>
	public void KeepPreviousThumbnails(string baseDirectory) {
		this.TemporaryFolderPath.Value = Path.Combine(baseDirectory, TemporaryFolderName);
		this.KeepsPreviousThumbnails.Value = true;
	}

	/// <summary>
	/// フォルダの名前が指定したものと同じ場合に、その親フォルダを取得します。
	/// </summary>
	/// <param name="path">フォルダのパス。</param>
	/// <param name="folderName">フォルダの名前。</param>
	/// <returns>親フォルダのパス。名前が違う場合は <c>null</c>。</returns>
	private static string? GetParentIfNamed(string path, string folderName) {
		var trimmed = Path.TrimEndingDirectorySeparator(path);
		return string.Equals(Path.GetFileName(trimmed), folderName, StringComparison.OrdinalIgnoreCase) ? Path.GetDirectoryName(trimmed) : null;
	}

	/// <summary>
	/// 2 つのパスが同じフォルダを指しているかどうかを、大文字と小文字、末尾の区切り文字を区別せずに調べます。
	/// </summary>
	/// <param name="left">比べるパス。</param>
	/// <param name="right">比べるパス。</param>
	/// <returns>同じ場合は <c>true</c>。</returns>
	private static bool PathEquals(string left, string? right) {
		return right is not null
			&& string.Equals(Path.TrimEndingDirectorySeparator(left), Path.TrimEndingDirectorySeparator(right), StringComparison.OrdinalIgnoreCase);
	}
}