using MediaDeck.Composition.Constants;
using MediaDeck.Composition.Interfaces;
using MediaDeck.Composition.Stores.Config.Model;
using MediaDeck.Composition.Stores.Config.Model.Objects;
using MediaDeck.Core.Models.CustomProperties;
using MediaDeck.Core.Models.DisplayItems;

namespace MediaDeck.ViewModels.Preferences.Config.DisplayItems;

/// <summary>
/// 詳細ペインに表示する項目の設定の ViewModel。
/// </summary>
public class DetailPanePlaceViewModel : DisplayItemPlaceViewModel {
	private readonly DisplayItemsConfigModel _config;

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
		stringProvider,
		customProperties) {
		this._config = config;
		this.Load();
	}

	/// <inheritdoc />
	protected override bool IsCustomized {
		get {
			return this._config.DetailPaneItems.Value is not null;
		}
	}

	/// <inheritdoc />
	protected override IEnumerable<DisplayItemRowViewModel> CreateRows() {
		return DisplayItemCatalog.ResolveDetailPaneItems(this._config.DetailPaneItems.Value).Select(this.CreateAddedRow);
	}

	/// <inheritdoc />
	protected override DisplayItemRowViewModel CreateAddedRow(string itemId) {
		// タグは、ほかの項目とは別にスクロールする専用の領域に表示するため、いちばん下から動かせない
		return new DisplayItemRowViewModel(itemId, this.StringProvider, this.CustomProperties, isPinned: itemId == DisplayItemIds.Tags);
	}

	/// <inheritdoc />
	protected override void Save(IReadOnlyList<DisplayItemRowViewModel> rows) {
		this._config.DetailPaneItems.Value = [.. rows.Select(x => new DisplayItemEntry(x.ItemId))];
	}

	/// <inheritdoc />
	protected override void ClearSettings() {
		this._config.DetailPaneItems.Value = null;
	}
}