using MediaDeck.Common.Base;
using MediaDeck.Composition.Interfaces;
using MediaDeck.Composition.Stores.Config.Model;
using MediaDeck.Core.Models.CustomProperties;
using MediaDeck.ViewModels.Preferences.Config.DisplayItems;

namespace MediaDeck.ViewModels.Preferences.Config;

/// <summary>
/// 詳細ペイン・グリッドのカード・ファイルのツールチップ・ステータスバーに表示する項目の設定ページの ViewModel。
/// </summary>
[Inject(InjectServiceLifetime.Transient)]
public class DisplayItemsConfigPageViewModel : ViewModelBase, IConfigPageViewModel {
	/// <summary>
	/// ページ名
	/// </summary>
	public string PageName {
		get;
	}

	/// <summary>
	/// ページのアイコン（Segoe Fluent Icons のグリフ文字）
	/// </summary>
	public string PageIconGlyph {
		get;
	} = "\uE8FD";

	/// <summary>
	/// ページの説明
	/// </summary>
	public string PageDescription {
		get;
	}

	/// <summary>
	/// 項目を表示する場所
	/// </summary>
	public IReadOnlyList<DisplayItemPlaceViewModel> Places {
		get;
	}

	/// <summary>
	/// 選択中の場所。画面側の選択が外れたときは <see langword="null"/> になる
	/// </summary>
	public BindableReactiveProperty<DisplayItemPlaceViewModel?> SelectedPlace {
		get;
	}

	/// <summary>
	/// 設定を表示する場所（最後に選択した場所）
	/// </summary>
	public BindableReactiveProperty<DisplayItemPlaceViewModel> CurrentPlace {
		get;
	}

	/// <summary>
	/// <see cref="DisplayItemsConfigPageViewModel"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="displayItemsConfig">表示する項目の設定モデル</param>
	/// <param name="customProperties">カスタムプロパティの設定</param>
	/// <param name="stringProvider">文字列プロバイダー</param>
	public DisplayItemsConfigPageViewModel(DisplayItemsConfigModel displayItemsConfig, IStringProvider stringProvider, CustomPropertiesManager customProperties) {
		this.PageName = stringProvider.GetString("Config_DisplayItems_Name");
		this.PageDescription = stringProvider.GetString("Config_DisplayItems_Description");
		this.Places = [
			new DetailPanePlaceViewModel(displayItemsConfig, stringProvider, customProperties).AddTo(this.CompositeDisposable),
			new OverlayPlaceViewModel(displayItemsConfig, stringProvider, customProperties).AddTo(this.CompositeDisposable),
			new InfoPlaceViewModel(displayItemsConfig, stringProvider, customProperties).AddTo(this.CompositeDisposable),
			new ToolTipPlaceViewModel(displayItemsConfig, stringProvider, customProperties).AddTo(this.CompositeDisposable),
			new StatusBarPlaceViewModel(displayItemsConfig, stringProvider, customProperties).AddTo(this.CompositeDisposable),
		];
		this.SelectedPlace = new BindableReactiveProperty<DisplayItemPlaceViewModel?>(this.Places[0]).AddTo(this.CompositeDisposable);
		this.CurrentPlace = this.SelectedPlace
			.OfType<DisplayItemPlaceViewModel?, DisplayItemPlaceViewModel>()
			.ToBindableReactiveProperty(this.Places[0])
			.AddTo(this.CompositeDisposable);
	}
}