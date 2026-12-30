using System.Globalization;

namespace MediaDeck.Composition.Constants;

/// <summary>
/// 詳細ペインとグリッドのカードに表示する項目の ID 定数。
/// 設定ファイルに保存するため、一度公開した値は変えない。
/// </summary>
public static class DisplayItemIds {
	/// <summary>プレビューの ID（詳細ペインだけで使う）。</summary>
	public const string Preview = "Preview";

	/// <summary>ファイル名の ID。</summary>
	public const string FileName = "FileName";

	/// <summary>お気に入りの ID。</summary>
	public const string Favorite = "Favorite";

	/// <summary>評価の ID。</summary>
	public const string Rate = "Rate";

	/// <summary>パスの ID。</summary>
	public const string FilePath = "FilePath";

	/// <summary>種類と拡張子の ID。</summary>
	public const string MediaType = "MediaType";

	/// <summary>日時（撮影日時。無い場合は作成日時）の ID。</summary>
	public const string DisplayTime = "DisplayTime";

	/// <summary>撮影日時の ID。</summary>
	public const string TakenTime = "TakenTime";

	/// <summary>カメラの ID。</summary>
	public const string Camera = "Camera";

	/// <summary>レンズの ID。</summary>
	public const string Lens = "Lens";

	/// <summary>作成日時の ID。</summary>
	public const string CreationTime = "CreationTime";

	/// <summary>更新日時の ID。</summary>
	public const string ModifiedTime = "ModifiedTime";

	/// <summary>最終アクセス日時（Windows）の ID。</summary>
	public const string LastAccessTime = "LastAccessTime";

	/// <summary>最終閲覧日時の ID。</summary>
	public const string LastViewedTime = "LastViewedTime";

	/// <summary>登録日時の ID。</summary>
	public const string RegisteredTime = "RegisteredTime";

	/// <summary>ファイルサイズの ID。</summary>
	public const string FileSize = "FileSize";

	/// <summary>解像度の ID。</summary>
	public const string Resolution = "Resolution";

	/// <summary>動画の長さの ID。</summary>
	public const string Duration = "Duration";

	/// <summary>PDF のページ数・アーカイブ内のファイル数の ID。</summary>
	public const string FileCount = "FileCount";

	/// <summary>使用回数の ID。</summary>
	public const string UsageCount = "UsageCount";

	/// <summary>メタデータの ID。</summary>
	public const string Metadata = "Metadata";

	/// <summary>説明の ID。</summary>
	public const string Description = "Description";

	/// <summary>タグの ID。</summary>
	public const string Tags = "Tags";

	/// <summary>
	/// カスタムプロパティのまとまり（詳細ペインだけで使う）
	/// </summary>
	public const string CustomProperties = "CustomProperties";

	/// <summary>
	/// 1 つのカスタムプロパティを表す項目の先頭に付ける文字。うしろにカスタムプロパティの ID が続く
	/// </summary>
	private const string CustomPropertyPrefix = "CustomProperty:";

	/// <summary>
	/// 1 つのカスタムプロパティを表す項目の ID を作成します。
	/// </summary>
	/// <param name="customPropertyId">カスタムプロパティID</param>
	/// <returns>項目の ID</returns>
	public static string CreateCustomPropertyItemId(int customPropertyId) {
		return string.Create(CultureInfo.InvariantCulture, $"{CustomPropertyPrefix}{customPropertyId}");
	}

	/// <summary>
	/// 項目の ID から、カスタムプロパティの ID を取り出します。
	/// </summary>
	/// <param name="itemId">項目の ID</param>
	/// <returns>カスタムプロパティID。1 つのカスタムプロパティを表す項目でない場合は <c>null</c></returns>
	public static int? GetCustomPropertyId(string itemId) {
		ArgumentNullException.ThrowIfNull(itemId);
		return itemId.StartsWith(CustomPropertyPrefix, StringComparison.Ordinal)
			&& int.TryParse(itemId.AsSpan(CustomPropertyPrefix.Length), NumberStyles.None, CultureInfo.InvariantCulture, out var customPropertyId)
				? customPropertyId
				: null;
	}
}