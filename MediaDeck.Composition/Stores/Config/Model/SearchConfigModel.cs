using GenJsonConfig.Attributes;
using MediaDeck.Composition.Enum;

namespace MediaDeck.Composition.Stores.Config.Model;

[Inject(InjectServiceLifetime.Singleton)]
[GenerateJsonConfigDto]
public class SearchConfigModel {
	/// <summary>
	/// 初期ロード件数
	/// </summary>
	public ReactiveProperty<int> InitialLoadCount { get; } = new(500);

	/// <summary>
	/// 増分読み込み件数
	/// </summary>
	public ReactiveProperty<int> IncrementalLoadCount { get; } = new(1000);

	/// <summary>
	/// 最大ロード件数
	/// </summary>
	public ReactiveProperty<int> MaxLoadCount { get; } = new(3000);

	/// <summary>
	/// 詳細ペインの日時項目から検索するときの粒度（定義にない番号は、同じ日として扱う）
	/// </summary>
	public ReactiveProperty<DetailDateSearchPrecision> DetailDateSearchPrecision {
		get;
	} = new(Enum.DetailDateSearchPrecision.Day);
}