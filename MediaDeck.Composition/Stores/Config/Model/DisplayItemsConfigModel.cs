using GenJsonConfig.Attributes;
using MediaDeck.Composition.Stores.Config.Model.Objects;

namespace MediaDeck.Composition.Stores.Config.Model;

/// <summary>
/// 詳細ペイン・グリッドのカード・ファイルのツールチップ・ステータスバーに、どの項目をどの順で表示するかの設定。
/// </summary>
/// <remarks>
/// どの設定も、<see langword="null"/> は一度も変えていない初期状態を表し、アプリの既定の項目を表示する。
/// 空の配列は、すべての項目を外した状態を表す。
/// </remarks>
[Inject(InjectServiceLifetime.Singleton)]
[GenerateJsonConfigDto]
public class DisplayItemsConfigModel {
	/// <summary>
	/// 詳細ペインに表示する項目（上から表示する順）
	/// </summary>
	public ReactiveProperty<DisplayItemEntry[]?> DetailPaneItems {
		get;
	} = new(null);

	/// <summary>
	/// サムネイルの上に重ねる項目と位置（同じ位置の項目は上から表示する順）
	/// </summary>
	public ReactiveProperty<OverlayItemPlacement[]?> OverlayItems {
		get;
	} = new(null);

	/// <summary>
	/// サムネイルの下に表示する項目（行ごとに、左から表示する順）
	/// </summary>
	public ReactiveProperty<DisplayItemEntry[][]?> InfoRows {
		get;
	} = new(null);

	/// <summary>
	/// ファイルのツールチップに表示する項目（上から表示する順）。どの表示モードでも共通で使う
	/// </summary>
	public ReactiveProperty<DisplayItemEntry[]?> ToolTipItems {
		get;
	} = new(null);

	/// <summary>
	/// 1 件だけ選択しているときに、ステータスバーに表示する項目（左から表示する順）
	/// </summary>
	public ReactiveProperty<DisplayItemEntry[]?> StatusBarItems {
		get;
	} = new(null);
}