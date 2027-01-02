using System.Linq.Expressions;
using MediaDeck.Common.Utilities;
using MediaDeck.Composition.Database;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces.Files;
using MediaDeck.Composition.Interfaces.Tags;
using MediaDeck.Composition.Tables;
using MediaDeck.Core.Models.CustomProperties;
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
	/// <param name="customProperties">カスタムプロパティの設定。null の場合、カスタムプロパティのフィルターには何も一致しません</param>
	/// <returns>フィルター条件</returns>
	public static FilterItem Create(IFilterItemObject filterItemObject, ITagsManager? tagsManager, CustomPropertiesManager? customProperties = null) {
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
			case FavoriteFilterItemObject favorite:
				return new FilterItem(x => x.IsFavorite == favorite.IsFavorite);
			case DateTimeFilterItemObject dateTime:
				// 「過去 30 日以内」などは日付が変わると範囲も変わるため、クエリのたびに今日の日付から求め直す
				return new FilterItem(() => DateTimeFilterExpressions.Build(dateTime, DateOnly.FromDateTime(DateTime.Today)));
			case FileSizeFilterItemObject fileSize:
				return CreateRangeFilter(x => x.FileSize, fileSize.MinBytes, fileSize.MaxBytes);
			case UsageCountFilterItemObject usageCount:
				return CreateRangeFilter(x => x.UsageCount, usageCount.Min, usageCount.Max);
			case ExtensionFilterItemObject extension:
				return CreateExtensionFilter(extension);
			case CameraFilterItemObject camera:
				return CreateCameraFilter(camera);
			case DescriptionFilterItemObject description:
				return CreateDescriptionFilter(description);
			case CustomPropertyFilterItemObject customProperty:
				return CreateCustomPropertyFilter(customProperty, customProperties);
			case TagPresenceFilterItemObject tagPresence:
				return new FilterItem(x => x.MediaItemTags.Any() == tagPresence.HasTags);
			case OrientationFilterItemObject orientation:
				return CreateOrientationFilter(orientation);
			case HealthStatusFilterItemObject healthStatus:
				var status = healthStatus.Status;
				return new FilterItem(x => x.HealthStatus == status);
			case CloudOnlyFilterItemObject cloudOnly:
				// 見つからないファイルは、どちらにも含めない
				return new FilterItem(x => x.IsExists && x.IsCloudOnly == cloudOnly.IsCloudOnly);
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
	/// 値の範囲（両端を含む）のフィルター条件を作ります。
	/// </summary>
	/// <typeparam name="T">値の型</typeparam>
	/// <param name="selector">値を取り出す式</param>
	/// <param name="min">下限。<c>null</c> の場合は下限なし</param>
	/// <param name="max">上限。<c>null</c> の場合は上限なし</param>
	/// <returns>フィルター条件。下限も上限もない場合は、何も一致しない条件</returns>
	private static FilterItem CreateRangeFilter<T>(Expression<Func<MediaItem, T>> selector, T? min, T? max) where T : struct {
		var lower = min is { } minValue ? Expression.GreaterThanOrEqual(selector.Body, Expression.Constant(minValue)) : null;
		var upper = max is { } maxValue ? Expression.LessThanOrEqual(selector.Body, Expression.Constant(maxValue)) : null;
		var body = lower is not null && upper is not null ? Expression.AndAlso(lower, upper) : lower ?? upper;
		return body is null
			? new FilterItem(x => false)
			: new FilterItem(Expression.Lambda<Func<MediaItem, bool>>(body, selector.Parameters));
	}

	/// <summary>
	/// 拡張子のフィルター条件を作ります。英字の大文字と小文字は区別しません。
	/// </summary>
	/// <param name="filter">拡張子のフィルターアイテムオブジェクト</param>
	/// <returns>フィルター条件</returns>
	private static FilterItem CreateExtensionFilter(ExtensionFilterItemObject filter) {
		Expression<Func<MediaItem, string>> filePath = x => x.FilePath;
		var matchesAny = filter.Extensions
			.Select(x => (Expression)SearchTypeConverters.BuildLikeBody(filePath.Body, $"%.{SqliteLikePattern.Escape(x)}"))
			.DefaultIfEmpty(Expression.Constant(false))
			.Aggregate(Expression.OrElse);
		var body = filter.SearchType == SearchTypeInclude.Include ? matchesAny : Expression.Not(matchesAny);
		return new FilterItem(Expression.Lambda<Func<MediaItem, bool>>(body, filePath.Parameters));
	}

	/// <summary>
	/// 撮影したカメラやレンズのフィルター条件を作ります。英字の大文字と小文字は区別しません。
	/// </summary>
	/// <remarks>
	/// 「SONY ILCE-7M4」のようにメーカーと機種を続けて入力しても見つかるよう、2 つをつないだ文字列から探す。
	/// 含まない条件では、機材が記録されていないファイルも残す。
	/// </remarks>
	/// <param name="filter">撮影したカメラやレンズのフィルターアイテムオブジェクト</param>
	/// <returns>フィルター条件</returns>
	private static FilterItem CreateCameraFilter(CameraFilterItemObject filter) {
		var pattern = SqliteLikePattern.Contains(filter.Text);
		var include = filter.SearchType == SearchTypeInclude.Include;
		return filter.Target == CameraFilterTarget.Camera
			? new FilterItem(x => EF.Functions.Like((x.CameraMake ?? string.Empty) + " " + (x.CameraModel ?? string.Empty), pattern, SqliteLikePattern.EscapeCharacter) == include)
			: new FilterItem(x => EF.Functions.Like(x.LensModel ?? string.Empty, pattern, SqliteLikePattern.EscapeCharacter) == include);
	}

	/// <summary>
	/// 説明のフィルター条件を作ります。英字の大文字と小文字は区別しません。
	/// </summary>
	/// <param name="filter">説明のフィルターアイテムオブジェクト</param>
	/// <returns>フィルター条件</returns>
	private static FilterItem CreateDescriptionFilter(DescriptionFilterItemObject filter) {
		var include = filter.SearchType == SearchTypeInclude.Include;
		if (filter.Text is not { } text) {
			return new FilterItem(x => (x.Description != string.Empty) == include);
		}
		var pattern = SqliteLikePattern.Contains(text);
		return new FilterItem(x => EF.Functions.Like(x.Description, pattern, SqliteLikePattern.EscapeCharacter) == include);
	}

	/// <summary>
	/// カスタムプロパティの値のフィルター条件を作ります。
	/// </summary>
	/// <param name="filter">カスタムプロパティの値のフィルターアイテムオブジェクト</param>
	/// <param name="customProperties">カスタムプロパティの設定</param>
	/// <returns>フィルター条件</returns>
	private static FilterItem CreateCustomPropertyFilter(CustomPropertyFilterItemObject filter, CustomPropertiesManager? customProperties) {
		// 設定は後から変わるため、クエリのたびに求め直す。
		// プロパティや選択肢が削除されたときは、知らないうちに一致するファイルが増えないよう、何も一致しない条件にする
		return new FilterItem(() => customProperties?.Find(filter.CustomPropertyId) is { } definition
			? CustomPropertySearch.Build(definition, filter.Operator, filter.Value) ?? (x => false)
			: x => false);
	}

	/// <summary>
	/// 画像や動画の向きのフィルター条件を作ります。幅と高さが分からないファイルは、どの向きにも一致しません。
	/// </summary>
	/// <param name="filter">画像や動画の向きのフィルターアイテムオブジェクト</param>
	/// <returns>フィルター条件</returns>
	private static FilterItem CreateOrientationFilter(OrientationFilterItemObject filter) {
		return filter.Orientation switch {
			MediaOrientation.Landscape => new FilterItem(x => x.Height > 0 && x.Width > x.Height),
			MediaOrientation.Portrait => new FilterItem(x => x.Width > 0 && x.Height > x.Width),
			MediaOrientation.Square => new FilterItem(x => x.Width > 0 && x.Width == x.Height),
			_ => throw new ArgumentOutOfRangeException(nameof(filter), filter.Orientation, null),
		};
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