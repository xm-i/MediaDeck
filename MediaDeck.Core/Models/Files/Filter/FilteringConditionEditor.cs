using MediaDeck.Common.Base;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces.Files;
using MediaDeck.Composition.Interfaces.Tags;
using MediaDeck.Composition.Objects;
using MediaDeck.Composition.Stores.State.Model.Objects;
using MediaDeck.Core.Models.Files.Filter.FilterItemObjects;

namespace MediaDeck.Core.Models.Files.Filter;

/// <summary>
/// フィルタリング条件
/// </summary>
/// <remarks>
/// Add***Filterメソッドでフィルタークリエイターを<see cref="FilterItemObjects"/>に追加し、
/// <see cref="RemoveFilter(IFilterItemObject)"/>メソッドで削除する。
/// </remarks>
public class FilteringConditionEditor : ModelBase {
	/// <param name="filterObject">復元用フィルターオブジェクト</param>
	public FilteringConditionEditor(FilterObject filterObject) {
		this.FilterObject = filterObject;
		this.DisplayName = filterObject.DisplayName;
		this.FilterItemObjects = this.FilterObject.FilterItemObjects;
	}

	/// <summary>
	/// 表示名
	/// </summary>
	public ReactiveProperty<string> DisplayName {
		get;
	}

	/// <summary>
	/// フィルター条件クリエイター
	/// </summary>
	public ObservableList<IFilterItemObject> FilterItemObjects {
		get;
	}

	/// <summary>
	/// フィルター保存用オブジェクト
	/// </summary>
	public FilterObject FilterObject {
		get;
	}

	/// <summary>
	/// フィルター追加
	/// </summary>
	/// <param name="filterItemObject">追加するフィルター</param>
	public void AddFilter(IFilterItemObject filterItemObject) {
		this.FilterItemObjects.Add(filterItemObject);
	}

	/// <summary>
	/// タグフィルター追加
	/// </summary>
	/// <param name="tag">タグ</param>
	/// <param name="searchType">検索タイプ</param>
	public void AddTagFilter(ITagModel tag, SearchTypeInclude searchType) {
		this.FilterItemObjects.Add(new TagFilterItemObject { TagId = tag.TagId, TagName = tag.TagName, SearchType = searchType });
	}

	/// <summary>
	/// ファイルパスフィルター追加
	/// </summary>
	/// <param name="text">ファイルパスに含まれる文字列</param>
	/// <param name="searchType">検索タイプ</param>
	public void AddFilePathFilter(string text, SearchTypeInclude searchType) {
		this.FilterItemObjects.Add(new FilePathFilterItemObject { Text = text, SearchType = searchType });
	}

	/// <summary>
	/// 評価フィルター追加
	/// </summary>
	/// <param name="rate">評価</param>
	/// <param name="searchType">検索タイプ</param>
	public void AddRateFilter(int rate, SearchTypeComparison searchType) {
		this.FilterItemObjects.Add(new RateFilterItemObject { Rate = rate, SearchType = searchType });
	}

	/// <summary>
	/// 解像度フィルター追加
	/// </summary>
	/// <param name="width">幅</param>
	/// <param name="height">高さ</param>
	/// <param name="searchType">検索タイプ</param>
	public void AddResolutionFilter(int? width, int? height, SearchTypeComparison searchType) {
		IFilterItemObject filterItemObject;
		if (width is { } w && height is { } h) {
			filterItemObject = new ResolutionFilterItemObject { Resolution = new ComparableSize(w, h), SearchType = searchType };
		} else {
			filterItemObject = new ResolutionFilterItemObject { Width = width, Height = height, SearchType = searchType };
		}
		this.FilterItemObjects.Add(filterItemObject);
	}

	/// <summary>
	/// メディアタイプフィルター追加
	/// </summary>
	/// <param name="mediaType">絞り込むメディアタイプ</param>
	public void AddMediaTypeFilter(MediaType mediaType) {
		this.FilterItemObjects.Add(new MediaTypeFilterItemObject { MediaType = mediaType });
	}

	/// <summary>
	/// 座標フィルター追加
	/// </summary>
	/// <param name="hasLocation">座標情報を含むか否か</param>
	public void AddLocationFilter(bool hasLocation) {
		this.FilterItemObjects.Add(new LocationFilterItemObject { Contains = hasLocation });
	}

	/// <summary>
	/// 座標範囲フィルター追加
	/// </summary>
	/// <param name="south">南端の緯度（度）</param>
	/// <param name="north">北端の緯度（度）</param>
	/// <param name="west">西端の経度（度）。東端より大きい場合は経度 180 度の線をまたぐ範囲になる</param>
	/// <param name="east">東端の経度（度）</param>
	public void AddLocationRangeFilter(double south, double north, double west, double east) {
		this.FilterItemObjects.Add(new LocationFilterItemObject { South = south, North = north, West = west, East = east });
	}

	/// <summary>
	///ファイル存在フィルター追加
	/// </summary>
	/// <param name="exists">ファイルが存在するか否か</param>
	public void AddExistsFilter(bool exists) {
		this.FilterItemObjects.Add(new ExistsFilterItemObject { Exists = exists });
	}

	/// <summary>
	/// フィルター削除
	/// </summary>
	/// <param name="filterItemObject">削除対象フィルタークリエイター</param>
	public void RemoveFilter(IFilterItemObject filterItemObject) {
		this.FilterItemObjects.Remove(filterItemObject);
	}
}