using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Data;

namespace MediaDeck.Views.Resources.Converters;

/// <summary>
/// タグカテゴリのカラーインデックス (0〜6) を <see cref="Style"/> に変換するコンバーターの基底クラス。
/// </summary>
public abstract class TagColorIndexToStyleConverterBase : IValueConverter {
	/// <summary>
	/// 参照するスタイルリソース名のプレフィックスを取得します。
	/// </summary>
	protected abstract string StyleKeyPrefix {
		get;
	}

	/// <inheritdoc />
	public object? Convert(object value, Type targetType, object parameter, string language) {
		var index = value is int rawIndex and >= 0 and <= 6 ? rawIndex : 0;
		var key = $"{this.StyleKeyPrefix}{index}";
		if (Application.Current?.Resources.TryGetValue(key, out var resource) == true && resource is Style style) {
			return style;
		}
		return null;
	}

	/// <inheritdoc />
	public object ConvertBack(object value, Type targetType, object parameter, string language) {
		throw new NotImplementedException();
	}
}

/// <summary>
/// タグカテゴリのカラーインデックス (0〜6) をタグチップ用 <see cref="Style"/> に変換するコンバーター。
/// </summary>
public class TagColorIndexToStyleConverter : TagColorIndexToStyleConverterBase {
	/// <inheritdoc />
	protected override string StyleKeyPrefix {
		get {
			return "TagChipStyle";
		}
	}
}

/// <summary>
/// タグカテゴリのカラーインデックス (0〜6) をタグチップ Border 用 <see cref="Style"/> に変換するコンバーター。
/// </summary>
public class TagColorIndexToBorderStyleConverter : TagColorIndexToStyleConverterBase {
	/// <inheritdoc />
	protected override string StyleKeyPrefix {
		get {
			return "TagChipBorderStyle";
		}
	}
}

/// <summary>
/// タグカテゴリのカラーインデックス (0〜6) をカテゴリ見出しドット用 <see cref="Style"/> に変換するコンバーター。
/// </summary>
public class TagColorIndexToDotStyleConverter : TagColorIndexToStyleConverterBase {
	/// <inheritdoc />
	protected override string StyleKeyPrefix {
		get {
			return "TagCategoryDotStyle";
		}
	}
}