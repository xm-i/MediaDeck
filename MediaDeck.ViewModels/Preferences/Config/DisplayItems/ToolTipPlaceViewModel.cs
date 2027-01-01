using MediaDeck.Composition.Interfaces;
using MediaDeck.Composition.Stores.Config.Model;
using MediaDeck.Core.Models.CustomProperties;
using MediaDeck.Core.Models.DisplayItems;

namespace MediaDeck.ViewModels.Preferences.Config.DisplayItems;

/// <summary>
/// ファイルのツールチップに表示する項目の設定の ViewModel。
/// </summary>
public class ToolTipPlaceViewModel : ItemListPlaceViewModel {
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
		config.ToolTipItems,
		DisplayItemCatalog.ResolveToolTipItems,
		stringProvider,
		customProperties) {
		this.Load();
	}
}