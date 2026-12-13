using MediaDeck.Common.Base;
using MediaDeck.Composition.Interfaces.Tags;

namespace MediaDeck.ViewModels.Tags;

/// <summary>
/// 新規タグ作成ダイアログの ViewModel クラス。
/// </summary>
[Inject(InjectServiceLifetime.Transient)]
public class NewTagDialogViewModel : ViewModelBase {
	private readonly ITagsManager _tagsManager;

	/// <summary>
	/// <see cref="NewTagDialogViewModel"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="tagsManager">タグマネージャー</param>
	public NewTagDialogViewModel(ITagsManager tagsManager) {
		this.TagName = new BindableReactiveProperty<string>(string.Empty).AddTo(this.CompositeDisposable);
		this.Ruby = new BindableReactiveProperty<string>(string.Empty).AddTo(this.CompositeDisposable);
		this.Detail = new BindableReactiveProperty<string>(string.Empty).AddTo(this.CompositeDisposable);
		this.SelectedCategory = new BindableReactiveProperty<ITagCategoryModel?>().AddTo(this.CompositeDisposable);
		this.Result = new BindableReactiveProperty<DialogResult>(DialogResult.None).AddTo(this.CompositeDisposable);
		this.CreatedTag = new BindableReactiveProperty<ITagModel?>().AddTo(this.CompositeDisposable);
		this.CancelCommand = new ReactiveCommand().AddTo(this.CompositeDisposable);
		this.CanCreate = this.TagName
			.Select(x => !string.IsNullOrWhiteSpace(x))
			.ToBindableReactiveProperty(false)
			.AddTo(this.CompositeDisposable);
		this.IsDuplicateName = this.TagName
			.Select(x => tagsManager.ValidateTagName(x) == TagNameValidationResult.Duplicate)
			.ToBindableReactiveProperty(false)
			.AddTo(this.CompositeDisposable);

		this.TagCategories = tagsManager.TagCategories.ToArray();
		var defaultCategory = this.TagCategories.FirstOrDefault();
		this.SelectedCategory.Value = defaultCategory;
		this._tagsManager = tagsManager;

		this.CancelCommand.Subscribe(_ => {
			this.Result.Value = DialogResult.Canceled;
		}).AddTo(this.CompositeDisposable);
	}

	/// <summary>
	/// タグ名
	/// </summary>
	public BindableReactiveProperty<string> TagName {
		get;
	}

	/// <summary>
	/// ふりがな
	/// </summary>
	public BindableReactiveProperty<string> Ruby {
		get;
	}

	/// <summary>
	/// タグ名が入力されていて作成できるかどうか
	/// </summary>
	public BindableReactiveProperty<bool> CanCreate {
		get;
	}

	/// <summary>
	/// 入力したタグ名と同じ名前のタグが既にあるかどうか。この場合は新規作成せずに既存のタグを使う
	/// </summary>
	public BindableReactiveProperty<bool> IsDuplicateName {
		get;
	}

	/// <summary>
	/// 詳細説明
	/// </summary>
	public BindableReactiveProperty<string> Detail {
		get;
	}

	/// <summary>
	/// 選択中のタグカテゴリー
	/// </summary>
	public BindableReactiveProperty<ITagCategoryModel?> SelectedCategory {
		get;
	}

	/// <summary>
	/// ダイアログの結果
	/// </summary>
	public BindableReactiveProperty<DialogResult> Result {
		get;
	}

	/// <summary>
	/// 作成されたタグモデル
	/// </summary>
	public BindableReactiveProperty<ITagModel?> CreatedTag {
		get;
	}

	/// <summary>
	/// タグカテゴリー一覧
	/// </summary>
	public ITagCategoryModel[] TagCategories {
		get;
	}

	/// <summary>
	/// キャンセルコマンド
	/// </summary>
	public ReactiveCommand CancelCommand {
		get;
	}

	/// <summary>
	/// 入力内容でタグを作成し、作成完了まで待機します。
	/// 呼び出し元（ダイアログ）は、このタスクの完了を待ってから <see cref="CreatedTag"/> を参照する必要があります。
	/// </summary>
	/// <returns>作成されたタグ。作成できなかった場合は <c>null</c>。</returns>
	public async Task<ITagModel?> CreateTagAsync() {
		var createdTag = await this._tagsManager.CreateTagImmediatelyAsync(
			this.SelectedCategory.Value?.TagCategoryId,
			this.TagName.Value,
			this.Ruby.Value,
			this.Detail.Value,
			[]);
		this.CreatedTag.Value = createdTag;
		this.Result.Value = DialogResult.Confirmed;
		return createdTag;
	}
}

/// <summary>
/// ダイアログの処理結果を表します。
/// </summary>
public enum DialogResult {
	/// <summary>未確定</summary>
	None,

	/// <summary>確定</summary>
	Confirmed,

	/// <summary>キャンセル</summary>
	Canceled
}