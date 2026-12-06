using MediaDeck.Common.Base;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces;
using MediaDeck.Core.Models.Files.Group;

namespace MediaDeck.ViewModels.Group;

/// <summary>
/// グループ化管理画面に表示する1行分の表示順設定項目を表す ViewModel クラス。
/// </summary>
public class GroupItemOrderViewModel : ViewModelBase {
	/// <summary>
	/// <see cref="GroupItemOrderViewModel"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="key">グルーピングキー。</param>
	/// <param name="stringProvider">多言語リソースプロバイダー。</param>
	/// <param name="moveUp">上へ移動コールバック。</param>
	/// <param name="moveDown">下へ移動コールバック。</param>
	public GroupItemOrderViewModel(
		GroupKey key,
		IStringProvider stringProvider,
		Action<GroupItemOrderViewModel> moveUp,
		Action<GroupItemOrderViewModel> moveDown) {
		this.Key = key;
		this.DisplayName = GroupKeyHelper.GetKeyDisplayName(key, stringProvider);
		this.IconGlyph = GroupKeyHelper.GetKeyIconGlyph(key);

		this.OrderNumber = new BindableReactiveProperty<int>(1).AddTo(this.CompositeDisposable);
		this.CanMoveUp = new BindableReactiveProperty<bool>(false).AddTo(this.CompositeDisposable);
		this.CanMoveDown = new BindableReactiveProperty<bool>(false).AddTo(this.CompositeDisposable);

		this.MoveUpCommand = this.CanMoveUp.ToReactiveCommand().AddTo(this.CompositeDisposable);
		this.MoveUpCommand.Subscribe(_ => {
			moveUp(this);
		}).AddTo(this.CompositeDisposable);

		this.MoveDownCommand = this.CanMoveDown.ToReactiveCommand().AddTo(this.CompositeDisposable);
		this.MoveDownCommand.Subscribe(_ => {
			moveDown(this);
		}).AddTo(this.CompositeDisposable);
	}

	/// <summary>
	/// グルーピングキーを取得します。
	/// </summary>
	public GroupKey Key {
		get;
	}

	/// <summary>
	/// 表示名を取得します。
	/// </summary>
	public string DisplayName {
		get;
	}

	/// <summary>
	/// アイコングリフを取得します。
	/// </summary>
	public string IconGlyph {
		get;
	}

	/// <summary>
	/// 1始まりの表示順番号を取得します。
	/// </summary>
	public BindableReactiveProperty<int> OrderNumber {
		get;
	}

	/// <summary>
	/// 上へ移動可能かどうかを取得します。
	/// </summary>
	public BindableReactiveProperty<bool> CanMoveUp {
		get;
	}

	/// <summary>
	/// 下へ移動可能かどうかを取得します。
	/// </summary>
	public BindableReactiveProperty<bool> CanMoveDown {
		get;
	}

	/// <summary>
	/// 表示順を1つ上へ移動するコマンドを取得します。
	/// </summary>
	public ReactiveCommand MoveUpCommand {
		get;
	}

	/// <summary>
	/// 表示順を1つ下へ移動するコマンドを取得します。
	/// </summary>
	public ReactiveCommand MoveDownCommand {
		get;
	}

	/// <summary>
	/// リスト内のインデックスと総数に基づいて表示順番号および移動可能状態を更新します。
	/// </summary>
	/// <param name="index">0始まりの現在のインデックス。</param>
	/// <param name="totalCount">総項目数。</param>
	public void UpdatePosition(int index, int totalCount) {
		this.OrderNumber.Value = index + 1;
		this.CanMoveUp.Value = index > 0;
		this.CanMoveDown.Value = index >= 0 && index < totalCount - 1;
	}
}