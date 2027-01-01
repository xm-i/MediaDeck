using System.Globalization;
using MediaDeck.Common.Base;
using MediaDeck.Common.Utilities;
using MediaDeck.Composition.Constants;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces;
using MediaDeck.Composition.Interfaces.MediaItemTypes.Models;
using MediaDeck.Composition.Interfaces.Tags;
using MediaDeck.Core.Models.CustomProperties;
using MediaDeck.Core.Models.Tags;

namespace MediaDeck.Core.Models.DisplayItems;

/// <summary>
/// グリッドのカード・ファイルのツールチップ・ステータスバーに表示する項目の文字列を作るクラス。
/// </summary>
[Inject(InjectServiceLifetime.Singleton)]
public class MediaCardItemFormatter {
	/// <summary>
	/// 塗りつぶした星のグリフ
	/// </summary>
	private const string RateGlyph = "\uE735";

	/// <summary>
	/// 塗りつぶしたハートのグリフ
	/// </summary>
	private const string FavoriteGlyph = "\uEB52";

	private readonly IStringProvider _stringProvider;
	private readonly CustomPropertiesManager _customProperties;

	/// <summary>
	/// <see cref="MediaCardItemFormatter"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="stringProvider">文字列プロバイダー</param>
	/// <param name="customProperties">カスタムプロパティの設定</param>
	public MediaCardItemFormatter(IStringProvider stringProvider, CustomPropertiesManager customProperties) {
		this._stringProvider = stringProvider;
		this._customProperties = customProperties;
	}

	/// <summary>
	/// カードに表示する内容を作ります。
	/// </summary>
	/// <param name="itemId">項目の ID</param>
	/// <param name="file">対象ファイル</param>
	/// <returns>表示する内容。値がない場合は <see cref="MediaCardItemText.Empty"/></returns>
	public MediaCardItemText Format(string itemId, IMediaItemModel file) {
		return itemId switch {
			DisplayItemIds.Favorite => file.IsFavorite ? new MediaCardItemText(string.Empty, FavoriteGlyph) : MediaCardItemText.Empty,
			DisplayItemIds.Rate => RateDisplayUtility.IsUnrated(file.Rate)
				? MediaCardItemText.Empty
				: new MediaCardItemText(file.Rate.ToString(CultureInfo.CurrentCulture), RateGlyph),
			DisplayItemIds.MediaType => new MediaCardItemText(this.GetTypeText(file), GetTypeGlyph(file.MediaType)),
			DisplayItemIds.UsageCount => new MediaCardItemText(FormatNumber(file.UsageCount), DisplayItemCatalog.GetIconGlyph(DisplayItemIds.UsageCount)),
			_ => new MediaCardItemText(this.GetText(itemId, file)),
		};
	}

	/// <summary>
	/// ツールチップの文字列を、1 項目 1 行で作ります。見ただけでは何の値か分からない項目には、名前を添えます。
	/// </summary>
	/// <param name="itemIds">項目の ID（上から表示する順）</param>
	/// <param name="file">対象ファイル</param>
	/// <returns>ツールチップ。値が 1 つもない場合は <see langword="null"/></returns>
	public string? FormatToolTip(IReadOnlyList<string> itemIds, IMediaItemModel file) {
		var lines = new List<string>();
		foreach (var itemId in itemIds) {
			var text = this.GetToolTipText(itemId, file);
			if (text.Length > 0) {
				lines.Add(IsSelfExplanatory(itemId)
					? text
					: this._stringProvider.GetString("SearchToken_ToolTipFormat", DisplayItemCatalog.GetName(itemId, this._stringProvider), text));
			}
		}
		return lines.Count == 0 ? null : string.Join("\n", lines);
	}

	/// <summary>
	/// どのファイルにも値がある項目かどうかを返します。値のない項目だけの行は、何も表示しなくても行の高さを保つ必要があります。
	/// </summary>
	/// <param name="itemId">項目の ID</param>
	/// <returns>どのファイルにも値がある場合は <see langword="true"/></returns>
	public static bool AlwaysHasText(string itemId) {
		return itemId is DisplayItemIds.FileName
			or DisplayItemIds.FilePath
			or DisplayItemIds.DisplayTime
			or DisplayItemIds.CreationTime
			or DisplayItemIds.ModifiedTime
			or DisplayItemIds.LastAccessTime
			or DisplayItemIds.RegisteredTime
			or DisplayItemIds.FileSize
			or DisplayItemIds.UsageCount;
	}

	/// <summary>
	/// 文字列の前にグリフを付ける項目かどうかを返します。
	/// </summary>
	/// <param name="itemId">項目の ID</param>
	/// <returns>グリフを付ける場合は <see langword="true"/></returns>
	public static bool HasGlyph(string itemId) {
		return itemId is DisplayItemIds.Favorite
			or DisplayItemIds.Rate
			or DisplayItemIds.MediaType
			or DisplayItemIds.UsageCount;
	}

	/// <summary>
	/// 長さがファイルによって大きく変わる項目かどうかを返します。1 行に並べて幅が足りないときは、この項目から縮めます。
	/// </summary>
	/// <param name="itemId">項目の ID</param>
	/// <returns>長さが大きく変わる場合は <see langword="true"/></returns>
	public static bool IsVariableLength(string itemId) {
		return itemId is DisplayItemIds.FileName
			or DisplayItemIds.FilePath
			or DisplayItemIds.Camera
			or DisplayItemIds.Lens
			or DisplayItemIds.Description
			or DisplayItemIds.Tags
			|| DisplayItemIds.GetCustomPropertyId(itemId) is not null;
	}

	/// <summary>
	/// 名前を添えなくても何の値か分かる項目かどうかを返します。カスタムプロパティは、値の文字列に名前も入っています。
	/// </summary>
	/// <param name="itemId">項目の ID</param>
	/// <returns>名前を添えなくてよい場合は <see langword="true"/></returns>
	private static bool IsSelfExplanatory(string itemId) {
		return itemId is DisplayItemIds.FileName
			or DisplayItemIds.FilePath
			or DisplayItemIds.Favorite
			or DisplayItemIds.Rate
			or DisplayItemIds.MediaType
			or DisplayItemIds.DisplayTime
			or DisplayItemIds.FileSize
			or DisplayItemIds.Resolution
			or DisplayItemIds.Duration
			or DisplayItemIds.FileCount
			|| DisplayItemIds.GetCustomPropertyId(itemId) is not null;
	}

	/// <summary>
	/// ツールチップに表示する値を取得します。
	/// </summary>
	/// <param name="itemId">項目の ID</param>
	/// <param name="file">対象ファイル</param>
	/// <returns>値（値がない場合は空文字列）</returns>
	private string GetToolTipText(string itemId, IMediaItemModel file) {
		return itemId switch {
			DisplayItemIds.Favorite => file.IsFavorite ? DisplayItemCatalog.GetName(itemId, this._stringProvider) : string.Empty,
			DisplayItemIds.Rate => RateDisplayUtility.IsUnrated(file.Rate) ? string.Empty : RateDisplayUtility.ToStarsText(file.Rate),
			DisplayItemIds.MediaType => this.GetTypeText(file),
			DisplayItemIds.UsageCount => FormatNumber(file.UsageCount),
			DisplayItemIds.Description => file.Description,
			_ => this.GetText(itemId, file),
		};
	}

	/// <summary>
	/// 値をそのまま文字列で表示する項目の、文字列を取得します。
	/// </summary>
	/// <param name="itemId">項目の ID</param>
	/// <param name="file">対象ファイル</param>
	/// <returns>文字列（値がない場合は空文字列）</returns>
	private string GetText(string itemId, IMediaItemModel file) {
		if (DisplayItemIds.GetCustomPropertyId(itemId) is { } customPropertyId) {
			return this.GetCustomPropertyText(customPropertyId, file);
		}
		return itemId switch {
			DisplayItemIds.FileName => GetDisplayName(file.FilePath),
			DisplayItemIds.FilePath => file.FilePath,
			DisplayItemIds.DisplayTime => FormatTime(file.TakenTime is { } takenTime && takenTime != default ? takenTime : file.CreationTime),
			DisplayItemIds.TakenTime => FormatTime(file.TakenTime),
			DisplayItemIds.Camera => CameraNameUtility.ToDisplayText(file.CameraMake, file.CameraModel),
			DisplayItemIds.Lens => file.LensModel ?? string.Empty,
			DisplayItemIds.CreationTime => FormatTime(file.CreationTime),
			DisplayItemIds.ModifiedTime => FormatTime(file.ModifiedTime),
			DisplayItemIds.LastAccessTime => FormatTime(file.LastAccessTime),
			DisplayItemIds.LastViewedTime => FormatTime(file.LastViewedTime),
			DisplayItemIds.RegisteredTime => FormatTime(file.RegisteredTime),
			DisplayItemIds.FileSize => FileSizeText.Format(file.FileSize),
			DisplayItemIds.Resolution => file.Resolution?.ToString() ?? string.Empty,
			DisplayItemIds.Duration => file.Duration is { } duration ? DurationText.Format(Math.Truncate(duration)) : string.Empty,
			DisplayItemIds.FileCount => this.GetFileCountText(file),
			DisplayItemIds.Description => GetFirstLine(file.Description),
			DisplayItemIds.Tags => this.GetTagsText(file.Tags),
			_ => throw new ArgumentOutOfRangeException(nameof(itemId), itemId, "Unsupported card item."),
		};
	}

	/// <summary>
	/// カスタムプロパティの値を取得します。何の値か分かるよう、付けた名前を添えます。
	/// </summary>
	/// <param name="customPropertyId">カスタムプロパティID</param>
	/// <param name="file">ファイル</param>
	/// <returns>名前と値。値がない場合は空文字</returns>
	private string GetCustomPropertyText(int customPropertyId, IMediaItemModel file) {
		if (this._customProperties.Find(customPropertyId) is not { } definition || file.CustomPropertyValues is not { } values) {
			return string.Empty;
		}
		var text = CustomPropertyValueText.Format(definition, values.Get(customPropertyId), this._stringProvider);
		return text.Length == 0 ? string.Empty : this._stringProvider.GetString("SearchToken_ToolTipFormat", definition.Name, text);
	}

	/// <summary>
	/// パスから、フォルダも含めた表示用の名前を取得します。
	/// </summary>
	/// <param name="filePath">パス</param>
	/// <returns>ファイル名またはフォルダ名</returns>
	private static string GetDisplayName(string filePath) {
		var name = Path.GetFileName(Path.TrimEndingDirectorySeparator(filePath));
		return name.Length == 0 ? filePath : name;
	}

	/// <summary>
	/// 種類を表す文字列（拡張子。フォルダは「フォルダ」）を取得します。
	/// </summary>
	/// <param name="file">対象ファイル</param>
	/// <returns>種類を表す文字列</returns>
	private string GetTypeText(IMediaItemModel file) {
		return file.MediaType == MediaType.FolderGroup
			? this._stringProvider.GetString("FolderGroup_Badge")
			: Path.GetExtension(file.FilePath).TrimStart('.').ToUpperInvariant();
	}

	/// <summary>
	/// 種類を表すグリフを取得します。
	/// </summary>
	/// <param name="mediaType">メディア種別</param>
	/// <returns>グリフ</returns>
	private static string GetTypeGlyph(MediaType mediaType) {
		return mediaType switch {
			MediaType.Image => "\uEB9F",
			MediaType.Video => "\uE714",
			MediaType.Pdf => "\uEA90",
			MediaType.Archive => "\uF012",
			MediaType.FolderGroup => "\uED41",
			_ => "\uE7C3",
		};
	}

	/// <summary>
	/// PDF のページ数、またはアーカイブ内のファイル数を、単位を付けた文字列にします。
	/// </summary>
	/// <param name="file">対象ファイル</param>
	/// <returns>単位を付けた文字列。数がない場合は空文字列</returns>
	private string GetFileCountText(IMediaItemModel file) {
		if (file.FileCount is not { } count) {
			return string.Empty;
		}
		return file.MediaType == MediaType.Pdf
			? this._stringProvider.GetPluralString("Pdf_PagesCountFormat", count)
			: this._stringProvider.GetPluralString("Archive_FilesCountFormat", count);
	}

	/// <summary>
	/// 説明文の、最初の空でない行を取得します。カードでは 1 行しか表示できないためです。
	/// </summary>
	/// <param name="description">説明文</param>
	/// <returns>最初の行（説明文がない場合は空文字列）</returns>
	private static string GetFirstLine(string? description) {
		return (description ?? string.Empty)
			.Split(['\r', '\n'], 2, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
			.FirstOrDefault(string.Empty);
	}

	/// <summary>
	/// タグの名前を、詳細ペインと同じカテゴリの順に並べてつなげます。読み込んだあとに統合されたタグは統合先の名前にし、削除されたタグは含めません。
	/// </summary>
	/// <param name="tags">タグ</param>
	/// <returns>つなげた文字列（タグがない場合は空文字列）</returns>
	private string GetTagsText(List<ITagModel> tags) {
		if (tags.Count == 0) {
			return string.Empty;
		}
		return this._stringProvider.JoinList(tags
			.Select(x => x.GetSurvivingTag())
			.Distinct()
			.Where(x => x.DisposeState == DisposeState.NotDisposed)
			.OrderBy(x => x.TagCategoryId ?? int.MaxValue)
			.ThenBy(x => x.TagName, StringComparer.CurrentCultureIgnoreCase)
			.ThenBy(x => x.TagId)
			.Select(x => x.TagName));
	}

	/// <summary>
	/// 日時を、現在のカルチャの短い日付と時刻の書式で文字列にします。
	/// </summary>
	/// <param name="time">日時</param>
	/// <returns>表示用の文字列。日時がない場合は空文字列</returns>
	private static string FormatTime(DateTime? time) {
		return time is { } value && value != default ? value.ToString("g", CultureInfo.CurrentCulture) : string.Empty;
	}

	/// <summary>
	/// 整数を桁区切り付きの文字列にします。
	/// </summary>
	/// <param name="value">整数</param>
	/// <returns>表示用の文字列</returns>
	private static string FormatNumber(long value) {
		return value.ToString("N0", CultureInfo.CurrentCulture);
	}
}