using MediaDeck.Common.Base;
using MediaDeck.Composition.Interfaces;
using MediaDeck.Core.Models.CustomProperties;

namespace MediaDeck.ViewModels.CustomProperties;

/// <summary>
/// カスタムプロパティと選択肢の名前の入力欄の ViewModel。入力が止まると保存し、使えない名前の間は保存しません。
/// </summary>
public class CustomPropertyNameEditViewModel : ViewModelBase {
	private static readonly TimeSpan _saveDelay = TimeSpan.FromMilliseconds(500);

	private readonly IStringProvider _stringProvider;
	private readonly Func<string, CustomPropertyNameValidationResult> _validate;
	private readonly Func<string, Task> _saveAsync;
	private string _savedName;

	/// <summary>
	/// <see cref="CustomPropertyNameEditViewModel"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="name">今の名前</param>
	/// <param name="stringProvider">文字列プロバイダー</param>
	/// <param name="validate">名前が使えるかを調べる関数</param>
	/// <param name="saveAsync">名前を保存する処理</param>
	public CustomPropertyNameEditViewModel(
		string name,
		IStringProvider stringProvider,
		Func<string, CustomPropertyNameValidationResult> validate,
		Func<string, Task> saveAsync) {
		this._savedName = name;
		this._stringProvider = stringProvider;
		this._validate = validate;
		this._saveAsync = saveAsync;
		this.Text = new BindableReactiveProperty<string>(name).AddTo(this.CompositeDisposable);
		this.ErrorMessage = new BindableReactiveProperty<string>(string.Empty).AddTo(this.CompositeDisposable);
		this.HasError = this.ErrorMessage.Select(x => x.Length > 0).ToBindableReactiveProperty(false).AddTo(this.CompositeDisposable);

		// 空や重複になっていないかは、保存を待たずに表示する
		this.Text.Skip(1).Subscribe(_ => this.UpdateErrorMessage()).AddTo(this.CompositeDisposable);
		this.Text.Skip(1)
			.Debounce(_saveDelay)
			.ObserveOnCurrentSynchronizationContext()
			.SubscribeAwait(async (_, _) => await this.CommitAsync(), AwaitOperation.Sequential)
			.AddTo(this.CompositeDisposable);
	}

	/// <summary>
	/// 入力中の名前を取得します。
	/// </summary>
	public BindableReactiveProperty<string> Text {
		get;
	}

	/// <summary>
	/// 名前が使えない理由を取得します。使える名前の間は空文字です。
	/// </summary>
	public BindableReactiveProperty<string> ErrorMessage {
		get;
	}

	/// <summary>
	/// 使えない名前が入力されているかどうかを取得します。
	/// </summary>
	public BindableReactiveProperty<bool> HasError {
		get;
	}

	/// <summary>
	/// まだ保存していない名前があれば保存します。使えない名前は保存しません。
	/// </summary>
	/// <returns>保存が終わると完了するタスク</returns>
	public async Task CommitAsync() {
		var name = this.Text.Value.Trim();
		if (name == this._savedName || this._validate(name) != CustomPropertyNameValidationResult.Valid) {
			return;
		}
		this._savedName = name;
		await this._saveAsync(name);
	}

	/// <summary>
	/// 保存されている名前に合わせます。保存していない入力があれば、書き換えずに残します。
	/// </summary>
	/// <param name="name">保存されている名前</param>
	public void Refresh(string name) {
		var hasUnsavedInput = this.Text.Value.Trim() != this._savedName;
		this._savedName = name;
		if (!hasUnsavedInput) {
			this.Text.Value = this.Text.Value.Trim() == name ? this.Text.Value : name;
		}
		// ほかの名前が変わって、重複でなくなることがある
		this.UpdateErrorMessage();
	}

	/// <summary>
	/// 入力中の名前が使えるかを調べて、使えない理由を表示します。
	/// </summary>
	private void UpdateErrorMessage() {
		this.ErrorMessage.Value = this._validate(this.Text.Value) switch {
			CustomPropertyNameValidationResult.Empty => this._stringProvider.GetString("CustomPropertyManager_NameEmptyError"),
			CustomPropertyNameValidationResult.Duplicate => this._stringProvider.GetString("CustomPropertyManager_NameDuplicateError"),
			_ => string.Empty,
		};
	}
}