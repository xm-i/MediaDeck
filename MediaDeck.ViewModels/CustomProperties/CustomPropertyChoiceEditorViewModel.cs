using System.Globalization;
using MediaDeck.Common.Base;
using MediaDeck.Composition.Interfaces;
using MediaDeck.Core.Models.CustomProperties;

namespace MediaDeck.ViewModels.CustomProperties;

/// <summary>
/// カスタムプロパティ管理画面の、選択肢 1 つの ViewModel。
/// </summary>
public class CustomPropertyChoiceEditorViewModel : ViewModelBase {
	private readonly IStringProvider _stringProvider;

	/// <summary>
	/// <see cref="CustomPropertyChoiceEditorViewModel"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="customPropertyId">選択肢を持つカスタムプロパティの ID</param>
	/// <param name="choice">選択肢</param>
	/// <param name="manager">カスタムプロパティの設定</param>
	/// <param name="stringProvider">文字列プロバイダー</param>
	/// <param name="move">並び順を 1 つ動かす処理（上は -1、下は 1）</param>
	public CustomPropertyChoiceEditorViewModel(
		int customPropertyId,
		CustomPropertyChoiceDefinition choice,
		CustomPropertiesManager manager,
		IStringProvider stringProvider,
		Action<CustomPropertyChoiceEditorViewModel, int> move) {
		ArgumentNullException.ThrowIfNull(choice);
		this._stringProvider = stringProvider;
		this.Id = choice.Id;
		this.Name = new CustomPropertyNameEditViewModel(
			choice.Name,
			stringProvider,
			x => manager.ValidateChoiceName(customPropertyId, x, choice.Id),
			x => manager.RenameChoiceAsync(customPropertyId, choice.Id, x)).AddTo(this.CompositeDisposable);
		this.CountText = new BindableReactiveProperty<string>(string.Empty).AddTo(this.CompositeDisposable);
		this.MoveUpCommand = new ReactiveCommand().AddTo(this.CompositeDisposable);
		this.MoveUpCommand.Subscribe(_ => move(this, -1)).AddTo(this.CompositeDisposable);
		this.MoveDownCommand = new ReactiveCommand().AddTo(this.CompositeDisposable);
		this.MoveDownCommand.Subscribe(_ => move(this, 1)).AddTo(this.CompositeDisposable);
	}

	/// <summary>
	/// 選択肢IDを取得します。
	/// </summary>
	public int Id {
		get;
	}

	/// <summary>
	/// 名前の入力欄を取得します。
	/// </summary>
	public CustomPropertyNameEditViewModel Name {
		get;
	}

	/// <summary>
	/// この選択肢を選んだファイルの件数の表示を取得します。まだ数えていない間は空文字です。
	/// </summary>
	public BindableReactiveProperty<string> CountText {
		get;
	}

	/// <summary>
	/// 1 つ上へ移すコマンドを取得します。
	/// </summary>
	public ReactiveCommand MoveUpCommand {
		get;
	}

	/// <summary>
	/// 1 つ下へ移すコマンドを取得します。
	/// </summary>
	public ReactiveCommand MoveDownCommand {
		get;
	}

	/// <summary>
	/// 追加したばかりで、名前の入力欄を選択した状態で表示するかどうかを取得または設定します。
	/// </summary>
	public bool IsNew {
		get;
		set;
	}

	/// <summary>
	/// 並び順での位置に合わせて、上下に移せるかどうかを更新します。
	/// </summary>
	/// <param name="index">位置</param>
	/// <param name="count">選択肢の数</param>
	public void UpdatePosition(int index, int count) {
		this.MoveUpCommand.ChangeCanExecute(index > 0);
		this.MoveDownCommand.ChangeCanExecute(index < count - 1);
	}

	/// <summary>
	/// 選んだファイルの件数を表示します。
	/// </summary>
	/// <param name="count">件数</param>
	public void UpdateCount(int count) {
		this.CountText.Value = this._stringProvider.GetPluralString("Common_ItemCountFormat", count, count.ToString("N0", CultureInfo.CurrentCulture));
	}

	/// <summary>
	/// スクリーンリーダーが読み上げる名前を返します。
	/// </summary>
	/// <returns>選択肢の名前</returns>
	public override string ToString() {
		return this.Name.Text.Value;
	}
}