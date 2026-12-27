using MediaDeck.Common.Utilities;
using MediaDeck.Composition.Database;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces.Files;
using MediaDeck.Composition.Interfaces.Tags;
using MediaDeck.Composition.Tables;
using MediaDeck.Core.Models.Files.Filter.FilterItemObjects;

namespace MediaDeck.Core.Models.Files.Filter;

public static class FilterItemFactory {
	/// <summary>
	/// フィルターアイテムオブジェクトからフィルター条件を作ります。タグの子孫は含めません。
	/// </summary>
	/// <param name="filterItemObject">フィルターアイテムオブジェクト</param>
	/// <returns>フィルター条件</returns>
	public static FilterItem Create<T>(T filterItemObject) where T : IFilterItemObject {
		return Create(filterItemObject, null);
	}

	/// <summary>
	/// フィルターアイテムオブジェクトからフィルター条件を作ります。
	/// </summary>
	/// <param name="filterItemObject">フィルターアイテムオブジェクト</param>
	/// <param name="tagsManager">タグフィルターで子孫タグも含めるためのタグマネージャー。null の場合は指定したタグだけを対象にします</param>
	/// <returns>フィルター条件</returns>
	public static FilterItem Create(IFilterItemObject filterItemObject, ITagsManager? tagsManager) {
		switch (filterItemObject) {
			case ExistsFilterItemObject ef:
				return new FilterItem(x => x.IsExists == ef.Exists);
			case FilePathFilterItemObject fpf:
				return CreateFilePathFilter(fpf);
			case LocationFilterItemObject lf:
				return CreateLocationFilter(lf);
			case MediaTypeFilterItemObject mtf:
				var mediaType = mtf.MediaType;
				return new FilterItem(x => x.MediaType == mediaType);
			case RateFilterItemObject rf:
				return new FilterItem(RateExpressions.BuildComparison(rf.SearchType, rf.Rate));
			case ResolutionFilterItemObject resolutionFilter:
				if (resolutionFilter.Width is { } w) {
					return new FilterItem(SearchTypeConverters.BuildComparisonExpression<MediaItem, int>(resolutionFilter.SearchType, x => x.Width, w));
				} else if (resolutionFilter.Height is { } h) {
					return new FilterItem(SearchTypeConverters.BuildComparisonExpression<MediaItem, int>(resolutionFilter.SearchType, x => x.Height, h));
				} else if (resolutionFilter.Resolution is { } r) {
					return new FilterItem(SearchTypeConverters.BuildComparisonExpression<MediaItem, long>(resolutionFilter.SearchType, x => (long)x.Width * x.Height, (long)r.Area));
				}
				throw new InvalidOperationException();
			case DurationFilterItemObject df:
				return new FilterItem(VideoDurationExpressions.BuildRange(df.MinSeconds, df.MaxSeconds));
			case TagFilterItemObject tf:
				return CreateTagFilter(tf, tagsManager);
			case FolderGroupFilterItemObject fgf:
				return new FilterItem(x => x.IsUnderFolderGroup == (fgf.SearchType == SearchTypeInclude.Include));
			default:
				throw new ArgumentException("undefined filter", nameof(filterItemObject));
		}
	}

	/// <summary>
	/// ファイルパスのフィルター条件を作ります。英字の大文字と小文字は区別しません。
	/// </summary>
	/// <param name="fpf">ファイルパスフィルターアイテムオブジェクト</param>
	/// <returns>フィルター条件</returns>
	private static FilterItem CreateFilePathFilter(FilePathFilterItemObject fpf) {
		var pattern = SqliteLikePattern.Contains(fpf.Text);
		return fpf.SearchType == SearchTypeInclude.Include
			? new FilterItem(x => EF.Functions.Like(x.FilePath, pattern, SqliteLikePattern.EscapeCharacter))
			: new FilterItem(x => !EF.Functions.Like(x.FilePath, pattern, SqliteLikePattern.EscapeCharacter));
	}

	/// <summary>
	/// 位置情報フィルターの条件を作ります。
	/// </summary>
	/// <remarks>
	/// 座標範囲は境界を含む。西端が東端より大きい場合は、経度 180 度の線をまたぐ範囲として扱う。
	/// </remarks>
	/// <param name="lf">位置情報フィルターアイテムオブジェクト</param>
	/// <returns>フィルター条件</returns>
	private static FilterItem CreateLocationFilter(LocationFilterItemObject lf) {
		if (lf.Text is { } text) {
			var pattern = SqliteLikePattern.Contains(text);
			return new FilterItem(x => EF.Functions.Like(x.Position!.DisplayName!, pattern, SqliteLikePattern.EscapeCharacter));
		}
		if (lf.Contains is { } b) {
			return new FilterItem(x => (x.Latitude == null && x.Longitude == null) != b);
		}
		if (lf.TryGetRange(out var south, out var north, out var west, out var east)) {
			if (west <= east) {
				return new FilterItem(x =>
					x.Latitude >= south && x.Latitude <= north &&
					x.Longitude >= west && x.Longitude <= east);
			}
			return new FilterItem(x =>
				x.Latitude >= south && x.Latitude <= north &&
				(x.Longitude >= west || x.Longitude <= east));
		}
		return new FilterItem(x => false);
	}

	/// <summary>
	/// タグのフィルター条件を作ります。
	/// </summary>
	/// <param name="tf">タグフィルターアイテムオブジェクト</param>
	/// <param name="tagsManager">子孫タグも含めるためのタグマネージャー。null の場合は指定したタグだけを対象にします</param>
	/// <returns>フィルター条件</returns>
	private static FilterItem CreateTagFilter(TagFilterItemObject tf, ITagsManager? tagsManager) {
		if (tf.TagId is not { } tagId) {
			return CreateLegacyTagNameFilter(tf, tagsManager);
		}
		var include = tf.SearchType == SearchTypeInclude.Include;
		if (tagsManager == null) {
			return new FilterItem(x => x.MediaItemTags.Any(mft => mft.TagId == tagId) == include);
		}
		// 親子関係は後から変わるため、クエリのたびに子孫タグを求め直す
		return new FilterItem(() => {
			var tagIds = tagsManager.GetSelfAndDescendantTagIds(tagId).ToArray();
			return x => x.MediaItemTags.Any(mft => tagIds.Contains(mft.TagId)) == include;
		});
	}

	/// <summary>
	/// ID を持たないタグのフィルター条件を、タグの名前で作ります。
	/// v2.0.0 以前の設定にあって、まだ移行していないか、その名前のタグが無いフィルターのための処理で、いずれ削除します（#608）。
	/// </summary>
	/// <param name="tf">タグフィルターアイテムオブジェクト</param>
	/// <param name="tagsManager">子孫タグも含めるためのタグマネージャー。null の場合は指定したタグだけを対象にします</param>
	/// <returns>フィルター条件</returns>
	private static FilterItem CreateLegacyTagNameFilter(TagFilterItemObject tf, ITagsManager? tagsManager) {
		var include = tf.SearchType == SearchTypeInclude.Include;
		if (tagsManager == null) {
			return new FilterItem(x => x.MediaItemTags.Select(mft => mft.Tag.TagName).Contains(tf.TagName) == include);
		}
		return new FilterItem(() => {
			var tagNames = GetSelfAndDescendantTagNames(tagsManager, tf.TagName);
			return x => x.MediaItemTags.Any(mft => tagNames.Contains(mft.Tag.TagName)) == include;
		});
	}

	/// <summary>
	/// 指定した名前のタグと、その子孫タグの名前を取得します。タグが見つからない場合は指定した名前だけを返します。
	/// </summary>
	private static string[] GetSelfAndDescendantTagNames(ITagsManager tagsManager, string tagName) {
		var tag = tagsManager.Tags.FirstOrDefault(x => SqliteNoCaseComparer.Instance.Equals(x.TagName, tagName));
		if (tag == null) {
			return [tagName];
		}
		var namesById = tagsManager.Tags.ToDictionary(x => x.TagId, x => x.TagName);
		return [.. tagsManager.GetSelfAndDescendantTagIds(tag.TagId)
			.Select(id => namesById.GetValueOrDefault(id))
			.OfType<string>()
			.DefaultIfEmpty(tagName)];
	}
}