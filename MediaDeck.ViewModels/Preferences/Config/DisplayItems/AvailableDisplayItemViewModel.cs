using MediaDeck.Common.Base;
using MediaDeck.Composition.Interfaces;
using MediaDeck.Core.Models.DisplayItems;

namespace MediaDeck.ViewModels.Preferences.Config.DisplayItems;

/// <summary>
/// 「追加できる項目」の 1 行の ViewModel。
/// </summary>
public class AvailableDisplayItemViewModel : ViewModelBase {
	/// <summary>
	/// <see cref="AvailableDisplayItemViewModel"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="itemId">項目の ID</param>
	/// <param name="stringProvider">文字列プロバイダー</param>
	/// <param name="add">「表示する項目」に追加する処理</param>
	public AvailableDisplayItemViewModel(string itemId, IStringProvider stringProvider, Action<AvailableDisplayItemViewModel> add) {
		this.ItemId = itemId;
		this.Name = DisplayItemCatalog.GetName(itemId, stringProvider);
		this.IconGlyph = DisplayItemCatalog.GetIconGlyph(itemId);
		this.AddToolTip = stringProvider.GetString("DisplayItems_AddFormat", this.Name);
		this.AddCommand = new ReactiveCommand().AddTo(this.CompositeDisposable);
		this.AddCommand.Subscribe(_ => add(this)).AddTo(this.CompositeDisposable);
	}

	/// <summary>
	/// 項目の ID を取得します。
	/// </summary>
	public string ItemId {
		get;
	}

	/// <summary>
	/// 表示名を取得します。
	/// </summary>
	public string Name {
		get;
	}

	/// <summary>
	/// アイコン（Segoe Fluent Icons のグリフ文字）を取得します。
	/// </summary>
	public string IconGlyph {
		get;
	}

	/// <summary>
	/// 追加するボタンの説明を取得します。どの行のボタンか分かるように、項目の名前を含みます。
	/// </summary>
	public string AddToolTip {
		get;
	}

	/// <summary>
	/// 「表示する項目」に追加するコマンドを取得します。
	/// </summary>
	public ReactiveCommand AddCommand {
		get;
	}

	/// <summary>
	/// スクリーンリーダーが読み上げる名前を返します。
	/// </summary>
	/// <returns>表示名</returns>
	public override string ToString() {
		return this.Name;
	}
}