using MediaDeck.Composition.Enum;

namespace MediaDeck.Core.Models.CustomProperties;

/// <summary>
/// カスタムプロパティの設定で選ぶ種類（<see cref="CustomPropertyMediaTypes"/>）と、ファイルの種類（<see cref="MediaType"/>）を対応させるヘルパー。
/// </summary>
public static class CustomPropertyMediaTypeHelper {
	/// <summary>
	/// 設定で選べる種類。<see cref="MediaType.Unknown"/> は含めない
	/// </summary>
	public static IReadOnlyList<MediaType> SelectableTypes {
		get;
	} = [.. Enum.GetValues<MediaType>().Where(x => ToFlag(x) != CustomPropertyMediaTypes.None)];

	/// <summary>
	/// ファイルの種類を、DB に保存する値にします。
	/// </summary>
	/// <param name="mediaType">ファイルの種類</param>
	/// <returns>DB に保存する値。設定で選べない種類の場合は <see cref="CustomPropertyMediaTypes.None"/></returns>
	public static CustomPropertyMediaTypes ToFlag(MediaType mediaType) {
		return mediaType switch {
			MediaType.Image => CustomPropertyMediaTypes.Image,
			MediaType.Video => CustomPropertyMediaTypes.Video,
			MediaType.Pdf => CustomPropertyMediaTypes.Pdf,
			MediaType.Archive => CustomPropertyMediaTypes.Archive,
			MediaType.FolderGroup => CustomPropertyMediaTypes.FolderGroup,
			_ => CustomPropertyMediaTypes.None,
		};
	}

	/// <summary>
	/// DB に保存した値に、ファイルの種類が含まれるかどうかを判定します。
	/// </summary>
	/// <param name="mediaTypes">DB に保存した値</param>
	/// <param name="mediaType">ファイルの種類</param>
	/// <returns>含まれる場合は <c>true</c>。設定で選べない種類は、いつも <c>false</c></returns>
	public static bool Includes(CustomPropertyMediaTypes mediaTypes, MediaType mediaType) {
		return (mediaTypes & ToFlag(mediaType)) != CustomPropertyMediaTypes.None;
	}
}