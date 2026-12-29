using MediaDeck.Composition.Constants;
using MediaDeck.Composition.Stores.Config.Model.Objects;
using MediaDeck.Core.Models.DisplayItems;

namespace MediaDeck.ViewModels.Panes.ViewerPanes;

/// <summary>
/// グリッドのカードに表示する項目と並び順。カードは、このインスタンスが入れ替わったときに表示を作り直します。
/// </summary>
/// <param name="overlayItems">サムネイルの上に重ねる項目と位置</param>
/// <param name="infoRows">サムネイルの下に表示する項目の ID（行ごとに、左から表示する順）</param>
/// <param name="formatter">項目の文字列を作るクラス</param>
public sealed class MediaCardLayout(IReadOnlyList<OverlayItemPlacement> overlayItems, IReadOnlyList<IReadOnlyList<string>> infoRows, MediaCardItemFormatter formatter) {
	/// <summary>
	/// サムネイルの上に重ねる項目と位置（同じ位置の項目は上から表示する順）
	/// </summary>
	public IReadOnlyList<OverlayItemPlacement> OverlayItems {
		get;
	} = overlayItems;

	/// <summary>
	/// サムネイルの下に表示する項目の ID（行ごとに、左から表示する順）
	/// </summary>
	public IReadOnlyList<IReadOnlyList<string>> InfoRows {
		get;
	} = infoRows;

	/// <summary>
	/// 項目の文字列を作るクラス
	/// </summary>
	public MediaCardItemFormatter Formatter {
		get;
	} = formatter;

	/// <summary>
	/// タグを表示するかどうか
	/// </summary>
	public bool ShowsTags {
		get;
	} = infoRows.Any(x => x.Contains(DisplayItemIds.Tags));

	/// <summary>
	/// カスタムプロパティを表示するかどうか
	/// </summary>
	public bool ShowsCustomProperties {
		get;
	} = overlayItems.Select(x => x.Item).Concat(infoRows.SelectMany(x => x)).Any(x => DisplayItemIds.GetCustomPropertyId(x) is not null);
}