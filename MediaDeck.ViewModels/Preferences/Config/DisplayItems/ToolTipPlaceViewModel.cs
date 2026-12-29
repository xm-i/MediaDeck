using MediaDeck.Composition.Interfaces;
using MediaDeck.Composition.Stores.Config.Model;
using MediaDeck.Composition.Stores.Config.Model.Objects;
using MediaDeck.Core.Models.CustomProperties;
using MediaDeck.Core.Models.DisplayItems;

namespace MediaDeck.ViewModels.Preferences.Config.DisplayItems;

/// <summary>
/// ファイルのツールチップに表示する項目の設定の ViewModel。
/// </summary>
public class ToolTipPlaceViewModel : DisplayItemPlaceViewModel {
	private readonly DisplayItemsConfigModel _config;

	/// <summary>
	/// <see cref="ToolTipPlaceViewModel"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="config">表示する項目の設定モデル</param>
	/// <param name="stringProvider">文字列プロバイダー</param>
	/// <param name="customProperties">カスタムプロパティの設定</param>
	public ToolTipPlaceViewModel(DisplayItemsConfigModel config, IStringProvider stringProvider, CustomPropertiesManager customProperties) : base(
		stringProvider.GetString("DisplayItems_ToolTip_Name"),
		stringProvider.GetString("DisplayItems_ToolTip_Hint"),
		stringProvider.GetString("DisplayItems_ToolTip_Note"),
		DisplayItemCatalog.ToolTipItems,
		allowsCustomProperties: true,
		stringProvider,
		customProperties) {
		this._config = config;
		this.Load();
	}

	/// <inheritdoc />
	protected override bool IsCustomized {
		get {
			return this._config.ToolTipItems.Value is not null;
		}
	}

	/// <inheritdoc />
	protected override IEnumerable<DisplayItemRowViewModel> CreateRows() {
		return DisplayItemCatalog.ResolveToolTipItems(this._config.ToolTipItems.Value).Select(this.CreateAddedRow);
	}

	/// <inheritdoc />
	protected override DisplayItemRowViewModel CreateAddedRow(string itemId) {
		return new DisplayItemRowViewModel(itemId, this.StringProvider, this.CustomProperties);
	}

	/// <inheritdoc />
	protected override void Save(IReadOnlyList<DisplayItemRowViewModel> rows) {
		this._config.ToolTipItems.Value = [.. rows.Select(x => new DisplayItemEntry(x.ItemId))];
	}

	/// <inheritdoc />
	protected override void ClearSettings() {
		this._config.ToolTipItems.Value = null;
	}
}