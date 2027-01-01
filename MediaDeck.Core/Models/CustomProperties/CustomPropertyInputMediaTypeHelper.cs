using MediaDeck.Composition.Enum;

namespace MediaDeck.Core.Models.CustomProperties;

/// <summary>
/// 値がなくても入力欄を表示する種類（<see cref="CustomPropertyInputMediaTypes"/>）と、ファイルの種類（<see cref="MediaType"/>）を対応させるヘルパー。
/// </summary>
public static class CustomPropertyInputMediaTypeHelper {
	/// <summary>
	/// 設定で選べる種類。<see cref="MediaType.Unknown"/> は含めない
	/// </summary>
	public static IReadOnlyList<MediaType> SelectableTypes {
		get;
	} = [.. Enum.GetValues<MediaType>().Where(x => ToFlag(x) != CustomPropertyInputMediaTypes.None)];

	/// <summary>
	/// ファイルの種類を、DB に保存する値にします。
	/// </summary>
	/// <param name="mediaType">ファイルの種類</param>
	/// <returns>DB に保存する値。設定で選べない種類の場合は <see cref="CustomPropertyInputMediaTypes.None"/></returns>
	public static CustomPropertyInputMediaTypes ToFlag(MediaType mediaType) {
		return mediaType switch {
			MediaType.Image => CustomPropertyInputMediaTypes.Image,
			MediaType.Video => CustomPropertyInputMediaTypes.Video,
			MediaType.Pdf => CustomPropertyInputMediaTypes.Pdf,
			MediaType.Archive => CustomPropertyInputMediaTypes.Archive,
			MediaType.FolderGroup => CustomPropertyInputMediaTypes.FolderGroup,
			_ => CustomPropertyInputMediaTypes.None,
		};
	}
}