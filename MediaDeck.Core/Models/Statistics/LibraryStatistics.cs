using MediaDeck.Composition.Enum;

namespace MediaDeck.Core.Models.Statistics;

/// <summary>
/// ライブラリの統計。
/// </summary>
/// <param name="TotalCount">全アイテム数。</param>
/// <param name="TotalFileSize">全アイテムの合計容量（バイト）。</param>
/// <param name="MediaTypes">種類別の件数と容量（件数の多い順）。</param>
/// <param name="TakenYears">撮影年別の件数（新しい年から）。</param>
/// <param name="NoTakenTimeCount">撮影日時の無いアイテム数。</param>
/// <param name="TopTags">使用回数の多いタグ。</param>
/// <param name="UntaggedCount">タグの付いていないアイテム数。</param>
/// <param name="UnratedCount">評価の付いていないアイテム数。</param>
/// <param name="MissingCount">実ファイルが見つからないアイテム数。</param>
public sealed record LibraryStatistics(
	long TotalCount,
	long TotalFileSize,
	IReadOnlyList<MediaTypeStatistics> MediaTypes,
	IReadOnlyList<YearStatistics> TakenYears,
	long NoTakenTimeCount,
	IReadOnlyList<TagUsageStatistics> TopTags,
	long UntaggedCount,
	long UnratedCount,
	long MissingCount);

/// <summary>
/// 種類別の件数と容量。
/// </summary>
/// <param name="MediaType">メディアの種類。</param>
/// <param name="Count">件数。</param>
/// <param name="FileSize">合計容量（バイト）。</param>
public sealed record MediaTypeStatistics(MediaType MediaType, long Count, long FileSize);

/// <summary>
/// 撮影年別の件数。
/// </summary>
/// <param name="Year">撮影年。</param>
/// <param name="Count">件数。</param>
public sealed record YearStatistics(int Year, long Count);

/// <summary>
/// タグの使用回数。
/// </summary>
/// <param name="TagId">タグ ID。</param>
/// <param name="TagName">タグ名。</param>
/// <param name="Count">付いているアイテム数。</param>
public sealed record TagUsageStatistics(int TagId, string TagName, long Count);

/// <summary>
/// プライバシーに配慮したライブラリ概要統計（タグ名やファイルパス等の識別情報を含まない数値のみ）。
/// </summary>
/// <param name="TotalCount">全アイテム数。</param>
/// <param name="TotalFileSize">全アイテムの合計容量（バイト）。</param>
/// <param name="MediaTypes">種類別の件数と容量（件数の多い順）。</param>
/// <param name="MissingCount">実ファイルが見つからないアイテム数。</param>
/// <param name="TagCount">タグ数。</param>
/// <param name="TagCategoryCount">タグカテゴリ数。</param>
/// <param name="AlbumCount">全アルバム数（スマートアルバムを含む）。</param>
/// <param name="SmartAlbumCount">スマートアルバム数。</param>
public sealed record LibraryOverviewStatistics(
	long TotalCount,
	long TotalFileSize,
	IReadOnlyList<MediaTypeStatistics> MediaTypes,
	long MissingCount,
	long TagCount,
	long TagCategoryCount,
	long AlbumCount,
	long SmartAlbumCount);