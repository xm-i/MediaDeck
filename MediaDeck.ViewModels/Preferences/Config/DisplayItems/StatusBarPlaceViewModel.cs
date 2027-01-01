using MediaDeck.Composition.Interfaces;
using MediaDeck.Composition.Stores.Config.Model;
using MediaDeck.Core.Models.CustomProperties;
using MediaDeck.Core.Models.DisplayItems;

namespace MediaDeck.ViewModels.Preferences.Config.DisplayItems;

/// <summary>
/// ステータスバーに表示する項目の設定の ViewModel。
/// </summary>
public class StatusBarPlaceViewModel : ItemListPlaceViewModel {
	/// <summary>
	/// <see cref="StatusBarPlaceViewModel"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="config">表示する項目の設定モデル</param>
	/// <param name="stringProvider">文字列プロバイダー</param>
	/// <param name="customProperties">カスタムプロパティの設定</param>
	public StatusBarPlaceViewModel(DisplayItemsConfigModel config, IStringProvider stringProvider, CustomPropertiesManager customProperties) : base(
		stringProvider.GetString("DisplayItems_StatusBar_Name"),
		stringProvider.GetString("DisplayItems_StatusBar_Hint"),
		stringProvider.GetString("DisplayItems_StatusBar_Note"),
		DisplayItemCatalog.StatusBarItems,
		allowsCustomProperties: true,
		config.StatusBarItems,
		DisplayItemCatalog.ResolveStatusBarItems,
		stringProvider,
		customProperties) {
		this.Load();
	}
}