using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces;
using MediaDeck.Composition.Interfaces.MediaItemTypes.ViewModels;

namespace MediaDeck.ViewModels.Thumbnails;

/// <summary>
/// 一括サムネイル再生成画面で使用するメディア種別およびパス表示の共通ヘルパー。
/// </summary>
internal static class BulkThumbnailMediaTypeHelper {
	/// <summary>
	/// メディアタイプに対応する Segoe Fluent Icons のグリフ文字を取得します。
	/// </summary>
	/// <param name="mediaType">メディアタイプ。</param>
	/// <returns>アイコングリフ文字列。</returns>
	public static string GetIconGlyph(MediaType mediaType) {
		return mediaType switch {
			MediaType.Image => "\uE91B",
			MediaType.Video => "\uE714",
			MediaType.Pdf => "\uEA90",
			MediaType.Archive => "\uF012",
			MediaType.FolderGroup => "\uE8B7",
			_ => "\uE8A5"
		};
	}

	/// <summary>
	/// メディアタイプのローカライズ済み表示名を取得します。
	/// </summary>
	/// <param name="mediaType">メディアタイプ。</param>
	/// <param name="stringProvider">文字列プロバイダー。</param>
	/// <returns>表示用メディアタイプ名。</returns>
	public static string GetDisplayName(MediaType mediaType, IStringProvider stringProvider) {
		var key = mediaType switch {
			MediaType.Image => "Group_MediaType_Image",
			MediaType.Video => "Group_MediaType_Video",
			MediaType.Pdf => "Group_MediaType_Pdf",
			MediaType.Archive => "Group_MediaType_Archive",
			MediaType.FolderGroup => "Group_MediaType_FolderGroup",
			_ => "Group_MediaType_Unknown"
		};
		return stringProvider.GetString(key);
	}

	/// <summary>
	/// ファイルまたはフォルダのフルパスから表示名（ファイル名またはフォルダ名）を抽出します。
	/// </summary>
	/// <param name="filePath">フルパス。</param>
	/// <returns>表示名。抽出できない場合は元のパス。</returns>
	public static string ExtractDisplayName(string filePath) {
		if (string.IsNullOrEmpty(filePath)) {
			return string.Empty;
		}
		var trimmed = filePath.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
		var name = Path.GetFileName(trimmed);
		return string.IsNullOrEmpty(name) ? filePath : name;
	}

	/// <summary>
	/// ファイルまたはフォルダのフルパスから親ディレクトリパスを抽出します。
	/// </summary>
	/// <param name="filePath">フルパス。</param>
	/// <returns>親ディレクトリパス。取得できない場合は空文字。</returns>
	public static string ExtractDirectoryPath(string filePath) {
		if (string.IsNullOrEmpty(filePath)) {
			return string.Empty;
		}
		var trimmed = filePath.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
		return Path.GetDirectoryName(trimmed) ?? string.Empty;
	}
}

/// <summary>
/// 一括サムネイル再生成ウィンドウで、メディア種別ごとの設定カードおよび内訳チップ表示に用いるセクション ViewModel。
/// </summary>
public sealed class BulkThumbnailConfigSectionViewModel {
	/// <summary>
	/// <see cref="BulkThumbnailConfigSectionViewModel"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="mediaType">対象のメディアタイプ。</param>
	/// <param name="itemCount">該当メディアタイプの対象アイテム件数。</param>
	/// <param name="config">メディアタイプ固有の設定 ViewModel。</param>
	/// <param name="stringProvider">文字列プロバイダー。</param>
	public BulkThumbnailConfigSectionViewModel(
		MediaType mediaType,
		int itemCount,
		IBulkThumbnailConfigViewModel config,
		IStringProvider stringProvider) {
		this.MediaType = mediaType;
		this.ItemCount = itemCount;
		this.Config = config;
		this.MediaIconGlyph = BulkThumbnailMediaTypeHelper.GetIconGlyph(mediaType);
		this.MediaTypeDisplayName = BulkThumbnailMediaTypeHelper.GetDisplayName(mediaType, stringProvider);
		this.ItemCountText = stringProvider.GetPluralString("BulkThumbnailRegeneration_ItemCountFormat", itemCount);
	}

	/// <summary>
	/// このセクションが対象とするメディアタイプ。
	/// </summary>
	public MediaType MediaType {
		get;
	}

	/// <summary>
	/// メディアタイプに対応するアイコングリフ。
	/// </summary>
	public string MediaIconGlyph {
		get;
	}

	/// <summary>
	/// ローカライズ済みのメディアタイプ表示名。
	/// </summary>
	public string MediaTypeDisplayName {
		get;
	}

	/// <summary>
	/// 該当メディアタイプの対象件数。
	/// </summary>
	public int ItemCount {
		get;
	}

	/// <summary>
	/// フォーマット済みの対象件数文字列。
	/// </summary>
	public string ItemCountText {
		get;
	}

	/// <summary>
	/// メディアタイプ固有の設定 ViewModel。
	/// </summary>
	public IBulkThumbnailConfigViewModel Config {
		get;
	}
}