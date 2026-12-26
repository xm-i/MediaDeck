using GenJsonConfig.Attributes;
using MediaDeck.Composition.Constants;

namespace MediaDeck.Composition.Stores.Config.Model;

[Inject(InjectServiceLifetime.Singleton)]
[GenerateJsonConfigDto]
public class PathConfigModel {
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
	/// 自動で保存された既定のフォルダが、今のデータの保存先と違う場所を指している場合に、今の保存先の既定に直します。
	/// </summary>
	/// <remarks>
	/// 既定値も絶対パスで保存されるため、データの保存先を移動したり、ドライブ文字が変わったりすると、元の場所を指したままになる。
	/// サムネイルと一時ファイルの両方が、同じフォルダの既定の名前を指している場合だけ、自動で保存された値とみなす。
	/// </remarks>
	/// <param name="baseDirectory">今のデータの保存先。</param>
	/// <returns>直した場合は <c>true</c>。</returns>
	public bool FollowBaseDirectory(string baseDirectory) {
		var thumbnailFolderName = Path.GetFileName(FilePathConstants.ThumbnailDirectoryPath);
		var savedBaseDirectory = GetParentIfNamed(this.ThumbnailFolderPath.Value, thumbnailFolderName);
		if (savedBaseDirectory is null
			|| !PathEquals(savedBaseDirectory, GetParentIfNamed(this.TemporaryFolderPath.Value, TemporaryFolderName))
			|| PathEquals(savedBaseDirectory, baseDirectory)) {
			return false;
		}
		this.ThumbnailFolderPath.Value = Path.Combine(baseDirectory, thumbnailFolderName);
		this.TemporaryFolderPath.Value = Path.Combine(baseDirectory, TemporaryFolderName);
		return true;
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