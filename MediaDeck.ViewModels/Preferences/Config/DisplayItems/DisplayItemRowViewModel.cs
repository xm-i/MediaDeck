using MediaDeck.Common.Base;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces;
using MediaDeck.Core.Models.CustomProperties;
using MediaDeck.Core.Models.DisplayItems;
using MediaDeck.Core.Primitives;

namespace MediaDeck.ViewModels.Preferences.Config.DisplayItems;

/// <summary>
/// 「表示する項目」の 1 行の ViewModel。
/// </summary>
public class DisplayItemRowViewModel : ViewModelBase {
	/// <summary>
	/// <see cref="DisplayItemRowViewModel"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="itemId">項目の ID</param>
	/// <param name="stringProvider">文字列プロバイダー</param>
	/// <param name="customProperties">カスタムプロパティの設定</param>
	/// <param name="isPinned">位置が決まっていて、並べ替えられないかどうか</param>
	public DisplayItemRowViewModel(string itemId, IStringProvider stringProvider, CustomPropertiesManager customProperties, bool isPinned = false) {
		this.ItemId = itemId;
		this.Name = DisplayItemCatalog.GetName(itemId, stringProvider, customProperties);
		this.IconGlyph = DisplayItemCatalog.GetIconGlyph(itemId, customProperties);
		this.IsPinned = isPinned;
		this.RemoveToolTip = stringProvider.GetString("DisplayItems_RemoveFormat", this.Name);
		this.CanMoveUp = new BindableReactiveProperty<bool>(false).AddTo(this.CompositeDisposable);
		this.CanMoveDown = new BindableReactiveProperty<bool>(false).AddTo(this.CompositeDisposable);
		this.MoveUpCommand = this.CanMoveUp.ToReactiveCommand(false).AddTo(this.CompositeDisposable);
		this.MoveDownCommand = this.CanMoveDown.ToReactiveCommand(false).AddTo(this.CompositeDisposable);
		this.RemoveCommand = new ReactiveCommand().AddTo(this.CompositeDisposable);
		this.SelectedCorner = new BindableReactiveProperty<DisplayObject<OverlayCorner>?>(null).AddTo(this.CompositeDisposable);
		this.CanJoinPrevious = new BindableReactiveProperty<bool>(false).AddTo(this.CompositeDisposable);
		this.JoinsPrevious = new BindableReactiveProperty<bool>(false).AddTo(this.CompositeDisposable);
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
	/// 位置が決まっていて、並べ替えられないかどうかを取得します。
	/// </summary>
	public bool IsPinned {
		get;
	}

	/// <summary>
	/// 外すボタンの説明を取得します。どの行のボタンか分かるように、項目の名前を含みます。
	/// </summary>
	public string RemoveToolTip {
		get;
	}

	/// <summary>
	/// 上へ移動できるかどうかを取得します。
	/// </summary>
	public BindableReactiveProperty<bool> CanMoveUp {
		get;
	}

	/// <summary>
	/// 下へ移動できるかどうかを取得します。
	/// </summary>
	public BindableReactiveProperty<bool> CanMoveDown {
		get;
	}

	/// <summary>
	/// 1 つ上へ移動するコマンドを取得します。
	/// </summary>
	public ReactiveCommand MoveUpCommand {
		get;
	}

	/// <summary>
	/// 1 つ下へ移動するコマンドを取得します。
	/// </summary>
	public ReactiveCommand MoveDownCommand {
		get;
	}

	/// <summary>
	/// 「表示する項目」から外すコマンドを取得します。
	/// </summary>
	public ReactiveCommand RemoveCommand {
		get;
	}

	/// <summary>
	/// 重ねる位置の選択肢を取得します。位置を選べない場所では空です。
	/// </summary>
	public IReadOnlyList<DisplayObject<OverlayCorner>> CornerOptions {
		get;
		init;
	} = [];

	/// <summary>
	/// 重ねる位置を選べるかどうかを取得します。
	/// </summary>
	public bool CanSelectCorner {
		get {
			return this.CornerOptions.Count > 0;
		}
	}

	/// <summary>
	/// 選択中の重ねる位置を取得します。位置を選べない場所では <see langword="null"/> です。
	/// </summary>
	public BindableReactiveProperty<DisplayObject<OverlayCorner>?> SelectedCorner {
		get;
	}

	/// <summary>
	/// 上の項目と同じ行に置けるかどうかを取得します。
	/// </summary>
	public BindableReactiveProperty<bool> CanJoinPrevious {
		get;
	}

	/// <summary>
	/// 上の項目と同じ行に置くかどうかを取得します。
	/// </summary>
	public BindableReactiveProperty<bool> JoinsPrevious {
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