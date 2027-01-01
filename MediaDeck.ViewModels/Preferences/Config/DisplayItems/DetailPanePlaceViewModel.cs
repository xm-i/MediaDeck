using MediaDeck.Composition.Constants;
using MediaDeck.Composition.Interfaces;
using MediaDeck.Composition.Stores.Config.Model;
using MediaDeck.Core.Models.CustomProperties;
using MediaDeck.Core.Models.DisplayItems;

namespace MediaDeck.ViewModels.Preferences.Config.DisplayItems;

/// <summary>
/// 詳細ペインに表示する項目の設定の ViewModel。
/// </summary>
public class DetailPanePlaceViewModel : ItemListPlaceViewModel {
	/// <summary>
	/// <see cref="DetailPanePlaceViewModel"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="config">表示する項目の設定モデル</param>
	/// <param name="stringProvider">文字列プロバイダー</param>
	/// <param name="customProperties">カスタムプロパティの設定</param>
	public DetailPanePlaceViewModel(DisplayItemsConfigModel config, IStringProvider stringProvider, CustomPropertiesManager customProperties) : base(
		stringProvider.GetString("DisplayItems_DetailPane_Name"),
		stringProvider.GetString("DisplayItems_DetailPane_Hint"),
		stringProvider.GetString("DisplayItems_DetailPane_Note"),
		DisplayItemCatalog.DetailPaneItems,
		allowsCustomProperties: false,
		config.DetailPaneItems,
		DisplayItemCatalog.ResolveDetailPaneItems,
		stringProvider,
		customProperties) {
		this.Load();
	}

	/// <inheritdoc />
	protected override DisplayItemRowViewModel CreateAddedRow(string itemId) {
		// タグは、ほかの項目とは別にスクロールする専用の領域に表示するため、いちばん下から動かせない
		return new DisplayItemRowViewModel(itemId, this.StringProvider, this.CustomProperties, isPinned: itemId == DisplayItemIds.Tags);
	}
}