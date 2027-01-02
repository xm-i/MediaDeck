using System.Collections.Generic;
using System.Globalization;
using MediaDeck.Common.Utilities;
using MediaDeck.Composition.Objects;
using XmpCore;

namespace MediaDeck.MediaItemTypes.Base.Models;

/// <summary>
/// XMP から評価とキーワードを取り出すクラス。
/// </summary>
internal static class XmpAnnotationParser {
	private const string XmpNamespace = "http://ns.adobe.com/xap/1.0/";
	private const string DublinCoreNamespace = "http://purl.org/dc/elements/1.1/";
	private const string LightroomNamespace = "http://ns.adobe.com/lightroom/1.0/";
	private const string DigiKamNamespace = "http://www.digikam.org/ns/1.0/";
	private const string MicrosoftPhotoNamespace = "http://ns.microsoft.com/photo/1.0/";
	private const string PhotoshopNamespace = "http://ns.adobe.com/photoshop/1.0/";

	/// <summary>
	/// 階層を持つキーワードが書かれている項目と、階層の区切り文字。同じ内容を別の書き方で並べて持つソフトがあるため、先に見つかった項目だけを使う。
	/// </summary>
	private static readonly (string Namespace, string Name, char Separator)[] HierarchicalProperties = [
		(LightroomNamespace, "hierarchicalSubject", '|'),
		(DigiKamNamespace, "TagsList", '/'),
		(MicrosoftPhotoNamespace, "LastKeywordXMP", '/'),
	];

	/// <summary>
	/// 使う名前空間を登録します。登録のない名前空間の項目を調べると、項目がないだけでも例外になるため。
	/// </summary>
	static XmpAnnotationParser() {
		var registry = XmpMetaFactory.SchemaRegistry;
		registry.RegisterNamespace(XmpNamespace, "xmp");
		registry.RegisterNamespace(DublinCoreNamespace, "dc");
		registry.RegisterNamespace(LightroomNamespace, "lr");
		registry.RegisterNamespace(DigiKamNamespace, "digiKam");
		registry.RegisterNamespace(MicrosoftPhotoNamespace, "MicrosoftPhoto");
		registry.RegisterNamespace(PhotoshopNamespace, "photoshop");
	}

	/// <summary>
	/// 評価とキーワードを取り出します。
	/// </summary>
	/// <param name="xmp">XMP</param>
	/// <returns>取り出した内容</returns>
	public static FileAnnotations Parse(IXmpMeta xmp) {
		return new(ParseRate(xmp.GetProperty(XmpNamespace, "Rating")?.Value), ParseKeywords(xmp));
	}

	/// <summary>
	/// .xmp ファイルが、どの拡張子のファイルの内容を書いたものかを取得します。
	/// </summary>
	/// <param name="xmp">XMP</param>
	/// <returns>拡張子（先頭のドットなし）。書かれていない場合は <c>null</c></returns>
	public static string? GetSidecarExtension(IXmpMeta xmp) {
		return xmp.GetProperty(PhotoshopNamespace, "SidecarForExtension")?.Value;
	}

	/// <summary>
	/// 階層のないキーワードから、キーワードの一覧を作ります。
	/// </summary>
	/// <param name="names">キーワード</param>
	/// <returns>重複を除いた一覧</returns>
	public static IReadOnlyList<KeywordPath> CreateFlatKeywords(IEnumerable<string> names) {
		return [.. names
			.Select(x => KeywordPath.Create([x]))
			.OfType<KeywordPath>()
			.DistinctBy(x => x.Name, SqliteNoCaseComparer.Instance)];
	}

	/// <summary>
	/// 評価を 0〜5 の整数に直します。小数は切り捨て、却下（-1）は評価なしと同じ 0 にします。
	/// </summary>
	/// <param name="text">書かれている評価</param>
	/// <returns>評価。書かれていない場合や読めない場合は <c>null</c></returns>
	private static int? ParseRate(string? text) {
		if (!double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var value) || double.IsNaN(value)) {
			return null;
		}
		return (int)Math.Clamp(Math.Floor(value), 0, RateDisplayUtility.MaxRate);
	}

	/// <summary>
	/// キーワードを取り出します。
	/// 階層の項目に出てくる名前は、階層のない項目にも並べて書かれているため、階層のほうだけを使います。
	/// </summary>
	/// <param name="xmp">XMP</param>
	/// <returns>キーワード</returns>
	private static IReadOnlyList<KeywordPath> ParseKeywords(IXmpMeta xmp) {
		var hierarchical = HierarchicalProperties
			.Select(x => GetValues(xmp, x.Namespace, x.Name)
				.Select(value => KeywordPath.Create(value.Split(x.Separator)))
				.OfType<KeywordPath>()
				.Distinct()
				.ToArray())
			.FirstOrDefault(x => x.Length > 0, []);
		var usedNames = hierarchical.SelectMany(x => x.SelfAndAncestors()).Select(x => x.Name).ToHashSet(SqliteNoCaseComparer.Instance);
		return [.. hierarchical, .. CreateFlatKeywords(GetValues(xmp, DublinCoreNamespace, "subject")).Where(x => !usedNames.Contains(x.Name))];
	}

	/// <summary>
	/// 複数の値を持つ項目の値を取得します。仕様と違って 1 つの値だけが直接書かれている場合は、その値を返します。
	/// </summary>
	/// <param name="xmp">XMP</param>
	/// <param name="schemaNamespace">名前空間</param>
	/// <param name="name">項目の名前</param>
	/// <returns>値の一覧</returns>
	private static IEnumerable<string> GetValues(IXmpMeta xmp, string schemaNamespace, string name) {
		if (xmp.GetProperty(schemaNamespace, name) is not { } property) {
			return [];
		}
		if (!property.Options.IsArray) {
			return property.Value is { } value ? [value] : [];
		}
		return Enumerable
			.Range(1, xmp.CountArrayItems(schemaNamespace, name))
			.Select(x => xmp.GetArrayItem(schemaNamespace, name, x)?.Value)
			.OfType<string>();
	}
}