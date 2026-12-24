using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Tables.Metadata;

namespace MediaDeck.Core.Models.Files.SearchConditions;

/// <summary>
/// メタデータキーの型情報と、使用可能な比較演算子を表す記述子。
/// </summary>
/// <param name="Key">メタデータのキー名。</param>
/// <param name="ValueKind">値の解釈種別。</param>
/// <param name="SupportedOperators">使用可能な比較演算子の一覧。</param>
/// <param name="Unit">数値入力欄の横に添える単位表記（任意）。</param>
public sealed record MetadataKeyDescriptor(
	string Key,
	MetadataValueKind ValueKind,
	IReadOnlyList<SearchTypeComparison> SupportedOperators,
	string? Unit = null);