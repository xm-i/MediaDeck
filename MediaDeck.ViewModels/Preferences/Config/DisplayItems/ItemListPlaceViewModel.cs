using MediaDeck.Composition.Interfaces;
using MediaDeck.Composition.Stores.Config.Model.Objects;
using MediaDeck.Core.Models.CustomProperties;

namespace MediaDeck.ViewModels.Preferences.Config.DisplayItems;

/// <summary>
/// 項目を 1 列に並べるだけの場所（詳細ペイン・ツールチップ・ステータスバー）の、表示する項目の設定の ViewModel。
/// </summary>
/// <remarks>
/// どの場所も、<see cref="DisplayItemEntry"/> の配列を同じ形で保存する。
/// </remarks>
public abstract class ItemListPlaceViewModel : DisplayItemPlaceViewModel {
	private readonly ReactiveProperty<DisplayItemEntry[]?> _setting;
	private readonly Func<IReadOnlyList<DisplayItemEntry?>?, IReadOnlyList<string>> _resolveItems;

	/// <summary>
	/// <see cref="ItemListPlaceViewModel"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="name">場所の名前</param>
	/// <param name="hint">並べ方の説明</param>
	/// <param name="note">項目を選んでも変わらない表示などの補足</param>
	/// <param name="builtInItems">この場所に表示できる、作り付けの項目の ID</param>
	/// <param name="allowsCustomProperties">カスタムプロパティも 1 つずつ表示できる場所かどうか</param>
	/// <param name="setting">この場所の項目を保存する設定</param>
	/// <param name="resolveItems">保存した設定から、表示する項目を決める処理</param>
	/// <param name="stringProvider">文字列プロバイダー</param>
	/// <param name="customProperties">カスタムプロパティの設定</param>
	protected ItemListPlaceViewModel(
		string name,
		string hint,
		string note,
		IReadOnlyList<string> builtInItems,
		bool allowsCustomProperties,
		ReactiveProperty<DisplayItemEntry[]?> setting,
		Func<IReadOnlyList<DisplayItemEntry?>?, IReadOnlyList<string>> resolveItems,
		IStringProvider stringProvider,
		CustomPropertiesManager customProperties) : base(name, hint, note, builtInItems, allowsCustomProperties, stringProvider, customProperties) {
		this._setting = setting;
		this._resolveItems = resolveItems;
	}

	/// <inheritdoc />
	protected override bool IsCustomized {
		get {
			return this._setting.Value is not null;
		}
	}

	/// <inheritdoc />
	protected override IEnumerable<DisplayItemRowViewModel> CreateRows() {
		return this._resolveItems(this._setting.Value).Select(this.CreateAddedRow);
	}

	/// <inheritdoc />
	protected override DisplayItemRowViewModel CreateAddedRow(string itemId) {
		return new DisplayItemRowViewModel(itemId, this.StringProvider, this.CustomProperties);
	}

	/// <inheritdoc />
	protected override void Save(IReadOnlyList<DisplayItemRowViewModel> rows) {
		this._setting.Value = [.. rows.Select(x => new DisplayItemEntry(x.ItemId))];
	}

	/// <inheritdoc />
	protected override void ClearSettings() {
		this._setting.Value = null;
	}
}