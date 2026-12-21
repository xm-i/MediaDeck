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
				return new FilterItem(x => x.FilePath.Contains(fpf.Text) == (fpf.SearchType == SearchTypeInclude.Include));
			case LocationFilterItemObject lf:
				if (lf.Text != null) {
					return new FilterItem(x => x.Position!.DisplayName!.Contains(lf.Text));
				}
				if (lf.Contains is { } b) {
					return new FilterItem(x => (x.Latitude == null && x.Longitude == null) != b);
				}
				if (lf.LeftTop != null && lf.RightBottom != null) {
					return new FilterItem(x =>
						lf.LeftTop.Latitude > x.Latitude &&
						x.Latitude > lf.RightBottom.Latitude &&
						lf.LeftTop.Longitude < x.Longitude &&
						lf.RightBottom.Longitude > x.Longitude);
				}
				return new FilterItem(x => false);
			case MediaTypeFilterItemObject mtf:
				var mediaType = mtf.MediaType;
				return new FilterItem(x => x.MediaType == mediaType);
			case RateFilterItemObject rf:
				return new FilterItem(SearchTypeConverters.BuildComparisonExpression<MediaItem, int>(rf.SearchType, x => x.Rate, rf.Rate));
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
				if (tagsManager == null) {
					return new FilterItem(x => x.MediaItemTags.Select(mft => mft.Tag.TagName).Contains(tf.TagName) == (tf.SearchType == SearchTypeInclude.Include));
				}
				// 親子関係は後から変わるため、クエリのたびに子孫タグの名前を求め直す
				return new FilterItem(() => {
					var tagNames = GetSelfAndDescendantTagNames(tagsManager, tf.TagName);
					var include = tf.SearchType == SearchTypeInclude.Include;
					return x => x.MediaItemTags.Any(mft => tagNames.Contains(mft.Tag.TagName)) == include;
				});
			case FolderGroupFilterItemObject fgf:
				return new FilterItem(x => x.IsUnderFolderGroup == (fgf.SearchType == SearchTypeInclude.Include));
			default:
				throw new ArgumentException("undefined filter", nameof(filterItemObject));
		}
	}

	/// <summary>
	/// 指定した名前のタグと、その子孫タグの名前を取得します。タグが見つからない場合は指定した名前だけを返します。
	/// </summary>
	private static string[] GetSelfAndDescendantTagNames(ITagsManager tagsManager, string tagName) {
		var tag = tagsManager.Tags.FirstOrDefault(x => x.TagName == tagName);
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