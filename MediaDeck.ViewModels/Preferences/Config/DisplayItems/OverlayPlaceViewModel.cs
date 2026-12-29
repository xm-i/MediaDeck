using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces;
using MediaDeck.Composition.Stores.Config.Model;
using MediaDeck.Composition.Stores.Config.Model.Objects;
using MediaDeck.Core.Models.CustomProperties;
using MediaDeck.Core.Models.DisplayItems;
using MediaDeck.Core.Primitives;

namespace MediaDeck.ViewModels.Preferences.Config.DisplayItems;

/// <summary>
/// サムネイルの上に重ねる項目と位置の設定の ViewModel。
/// </summary>
public class OverlayPlaceViewModel : DisplayItemPlaceViewModel {
	private readonly DisplayItemsConfigModel _config;
	private readonly DisplayObject<OverlayCorner>[] _cornerOptions;

	/// <summary>
	/// <see cref="OverlayPlaceViewModel"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="config">表示する項目の設定モデル</param>
	/// <param name="stringProvider">文字列プロバイダー</param>
	/// <param name="customProperties">カスタムプロパティの設定</param>
	public OverlayPlaceViewModel(DisplayItemsConfigModel config, IStringProvider stringProvider, CustomPropertiesManager customProperties) : base(
		stringProvider.GetString("DisplayItems_Overlay_Name"),
		stringProvider.GetString("DisplayItems_Overlay_Hint"),
		stringProvider.GetString("DisplayItems_Overlay_Note"),
		DisplayItemCatalog.OverlayItems,
		allowsCustomProperties: true,
		stringProvider,
		customProperties) {
		this._config = config;
		this._cornerOptions = [
			new(stringProvider.GetString("DisplayItems_Corner_TopLeft"), OverlayCorner.TopLeft),
			new(stringProvider.GetString("DisplayItems_Corner_TopRight"), OverlayCorner.TopRight),
			new(stringProvider.GetString("DisplayItems_Corner_BottomLeft"), OverlayCorner.BottomLeft),
			new(stringProvider.GetString("DisplayItems_Corner_BottomRight"), OverlayCorner.BottomRight),
		];
		this.Load();
	}

	/// <inheritdoc />
	protected override bool IsCustomized {
		get {
			return this._config.OverlayItems.Value is not null;
		}
	}

	/// <inheritdoc />
	protected override IEnumerable<DisplayItemRowViewModel> CreateRows() {
		return DisplayItemCatalog.ResolveOverlayItems(this._config.OverlayItems.Value).Select(this.CreateRow);
	}

	/// <inheritdoc />
	protected override DisplayItemRowViewModel CreateAddedRow(string itemId) {
		// 初期状態で重ねている項目は元の位置に戻し、それ以外は、初期状態で空いている左上に足す
		return this.CreateRow(DisplayItemCatalog.DefaultOverlayItems.FirstOrDefault(x => x.Item == itemId)
			?? new OverlayItemPlacement(itemId, OverlayCorner.TopLeft));
	}

	/// <inheritdoc />
	protected override void Save(IReadOnlyList<DisplayItemRowViewModel> rows) {
		var current = DisplayItemCatalog.ResolveOverlayItems(this._config.OverlayItems.Value);
		this._config.OverlayItems.Value = [
			.. rows.Select(x => new OverlayItemPlacement(
				x.ItemId,
				// 画面側の選択が外れて null が届いたときは、今の位置のままにする
				x.SelectedCorner.Value?.Value ?? current.FirstOrDefault(y => y.Item == x.ItemId)?.Corner ?? OverlayCorner.TopLeft)),
		];
	}

	/// <inheritdoc />
	protected override void ClearSettings() {
		this._config.OverlayItems.Value = null;
	}

	/// <summary>
	/// 重ねる項目の行を作ります。
	/// </summary>
	/// <param name="placement">重ねる項目と位置</param>
	/// <returns>重ねる項目の行</returns>
	private DisplayItemRowViewModel CreateRow(OverlayItemPlacement placement) {
		var row = new DisplayItemRowViewModel(placement.Item, this.StringProvider, this.CustomProperties) { CornerOptions = this._cornerOptions };
		row.SelectedCorner.Value = this._cornerOptions.First(x => x.Value == placement.Corner);
		row.SelectedCorner
			.Skip(1)
			.Where(x => x is not null)
			.Subscribe(_ => this.OnRowChanged())
			.AddTo(this.CompositeDisposable);
		return row;
	}
}