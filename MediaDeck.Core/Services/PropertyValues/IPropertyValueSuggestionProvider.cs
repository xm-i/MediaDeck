namespace MediaDeck.Core.Services.PropertyValues;

/// <summary>
/// データベースに保存されている <c>prop.</c> 検索用の文字列値候補を提供するサービス。
/// </summary>
public interface IPropertyValueSuggestionProvider {
	/// <summary>
	/// 組み込みプロパティに登録されている値候補を返します。
	/// </summary>
	/// <param name="propertyName">プロパティ名（大文字・小文字を区別しない）。</param>
	/// <param name="filter">絞り込み文字列（省略時または空白のみの場合は先頭候補を返す）。</param>
	/// <param name="maxCount">返す候補の最大件数。</param>
	/// <param name="cancellationToken">キャンセル・トークン。</param>
	/// <returns>値候補と全件網羅フラグ。</returns>
	public Task<PropertyValueSuggestionResult> GetMediaItemPropertyValuesAsync(
		string propertyName,
		string? filter = null,
		int maxCount = 50,
		CancellationToken cancellationToken = default);

	/// <summary>
	/// 文字型カスタムプロパティに登録されている値候補を返します。
	/// </summary>
	/// <param name="customPropertyId">カスタムプロパティ ID。</param>
	/// <param name="filter">絞り込み文字列（省略時または空白のみの場合は先頭候補を返す）。</param>
	/// <param name="maxCount">返す候補の最大件数。</param>
	/// <param name="cancellationToken">キャンセル・トークン。</param>
	/// <returns>値候補と全件網羅フラグ。</returns>
	public Task<PropertyValueSuggestionResult> GetCustomPropertyValuesAsync(
		int customPropertyId,
		string? filter = null,
		int maxCount = 50,
		CancellationToken cancellationToken = default);

	/// <summary>
	/// キャッシュされているすべての値候補を無効化します。
	/// </summary>
	public void Invalidate();
}