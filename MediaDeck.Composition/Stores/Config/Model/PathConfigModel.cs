using GenJsonConfig.Attributes;
using MediaDeck.Composition.Constants;

namespace MediaDeck.Composition.Stores.Config.Model;

[Inject(InjectServiceLifetime.Singleton)]
[GenerateJsonConfigDto]
public class PathConfigModel {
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
	} = new(Path.Combine(FilePathConstants.BaseDirectory, "temp"));

	/// <summary>
	/// FFMpegフォルダパス。空欄のときはアプリに付属の FFmpeg を使う。
	/// </summary>
	/// <remarks>実際に使うフォルダは <see cref="Utils.FFMpegFolderPathResolver"/> で決める。</remarks>
	public ReactiveProperty<string> FFMpegFolderPath {
		get;
	} = new(string.Empty);
}