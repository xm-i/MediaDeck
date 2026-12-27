using MediaDeck.Common.Base;
using MediaDeck.Composition.Interfaces.Tags;

namespace MediaDeck.ViewModels.Tags;

/// <summary>
/// 新規タグ作成ダイアログの ViewModel クラス。
/// </summary>
[Inject(InjectServiceLifetime.Transient)]
public class NewTagDialogViewModel : ViewModelBase, ITagAliasOwner {
	private readonly ITagsManager _tagsManager;
	private readonly ObservableList<TagAliasViewModel> _tagAliases = [];

	/// <summary>
	/// タグまたはタグカテゴリーの作成が終わるのを待っている間かどうか。
	/// 待っている間もボタンと Enter キーは効くため、同じ名前のカテゴリーが 2 つできることと、
	/// 作成中のカテゴリーが選ばれる前にタグが作られることを防ぐ。
	/// </summary>
	private bool _isCreating;

	/// <summary>
	/// <see cref="NewTagDialogViewModel"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="tagsManager">タグマネージャー</param>
	/// <param name="tagModelFactory">タグモデルファクトリー</param>
	public NewTagDialogViewModel(ITagsManager tagsManager, ITagModelFactory tagModelFactory) {
		this.TagName = new BindableReactiveProperty<string>(string.Empty).AddTo(this.CompositeDisposable);
		this.Ruby = new BindableReactiveProperty<string>(string.Empty).AddTo(this.CompositeDisposable);
		this.Detail = new BindableReactiveProperty<string>(string.Empty).AddTo(this.CompositeDisposable);
		this.SelectedCategory = new BindableReactiveProperty<ITagCategoryModel?>().AddTo(this.CompositeDisposable);
		this.NewCategoryName = new BindableReactiveProperty<string>(string.Empty).AddTo(this.CompositeDisposable);
		this.NewCategoryDetail = new BindableReactiveProperty<string>(string.Empty).AddTo(this.CompositeDisposable);
		this.CanCreateCategory = this.NewCategoryName
			.Select(x => !string.IsNullOrWhiteSpace(x))
			.ToBindableReactiveProperty(false)
			.AddTo(this.CompositeDisposable);
		this.Result = new BindableReactiveProperty<DialogResult>(DialogResult.None).AddTo(this.CompositeDisposable);
		this.CreatedTag = new BindableReactiveProperty<ITagModel?>().AddTo(this.CompositeDisposable);
		this.CancelCommand = new ReactiveCommand().AddTo(this.CompositeDisposable);
		this.AddTagAliasCommand = new ReactiveCommand().AddTo(this.CompositeDisposable);
		this.RemoveTagAliasCommand = new ReactiveCommand<TagAliasViewModel>().AddTo(this.CompositeDisposable);
		this.TagAliases = this._tagAliases.ToNotifyCollectionChanged(SynchronizationContextCollectionEventDispatcher.Current).AddTo(this.CompositeDisposable);
		this.CanCreate = this.TagName
			.Select(x => !string.IsNullOrWhiteSpace(x))
			.ToBindableReactiveProperty(false)
			.AddTo(this.CompositeDisposable);
		this.IsDuplicateName = this.TagName
			.Select(x => tagsManager.ValidateTagName(x) == TagNameValidationResult.Duplicate)
			.ToBindableReactiveProperty(false)
			.AddTo(this.CompositeDisposable);

		// ダイアログ内で作成したカテゴリーもすぐ選べるよう、タグマネージャーの一覧に追従する
		this.TagCategories = tagsManager.TagCategories
			.ToNotifyCollectionChanged(SynchronizationContextCollectionEventDispatcher.Current)
			.AddTo(this.CompositeDisposable);
		var defaultCategory = this.TagCategories.FirstOrDefault();
		this.SelectedCategory.Value = defaultCategory;
		this._tagsManager = tagsManager;

		this.CancelCommand.Subscribe(_ => {
			this.Result.Value = DialogResult.Canceled;
		}).AddTo(this.CompositeDisposable);

		this.AddTagAliasCommand.Subscribe(_ => {
			this._tagAliases.Add(new TagAliasViewModel(tagModelFactory.CreateAlias(), this));
		}).AddTo(this.CompositeDisposable);

		this.RemoveTagAliasCommand.Subscribe(x => {
			if (this._tagAliases.Remove(x)) {
				x.Model.Dispose();
				x.Dispose();
			}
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
	public INotifyCollectionChangedSynchronizedViewList<ITagCategoryModel> TagCategories {
		get;
	}

	/// <summary>
	/// 新しく作成するタグカテゴリーの名前
	/// </summary>
	public BindableReactiveProperty<string> NewCategoryName {
		get;
	}

	/// <summary>
	/// 新しく作成するタグカテゴリーの説明
	/// </summary>
	public BindableReactiveProperty<string> NewCategoryDetail {
		get;
	}

	/// <summary>
	/// 新しいタグカテゴリーの名前が入力されていて作成できるかどうか
	/// </summary>
	public BindableReactiveProperty<bool> CanCreateCategory {
		get;
	}

	/// <summary>
	/// 入力中のタグ別名（エイリアス）一覧
	/// </summary>
	public INotifyCollectionChangedSynchronizedViewList<TagAliasViewModel> TagAliases {
		get;
	}

	/// <summary>
	/// タグ別名を追加するコマンド
	/// </summary>
	public ReactiveCommand AddTagAliasCommand {
		get;
	}

	/// <summary>
	/// タグ別名を削除するコマンド
	/// </summary>
	public ReactiveCommand<TagAliasViewModel> RemoveTagAliasCommand {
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
	/// <returns>作成されたタグ。作成できなかった場合と、前の作成がまだ終わっていない場合は <c>null</c>。</returns>
	public async Task<ITagModel?> CreateTagAsync() {
		if (this._isCreating) {
			return null;
		}

		this._isCreating = true;
		try {
			// 別名欄を追加しただけで空のままの行は保存しない
			var aliases = this._tagAliases
				.Select(x => x.Model)
				.Where(x => !string.IsNullOrWhiteSpace(x.Alias))
				.ToArray();
			var createdTag = await this._tagsManager.CreateTagImmediatelyAsync(
				this.SelectedCategory.Value?.TagCategoryId,
				this.TagName.Value,
				this.Ruby.Value,
				this.Detail.Value,
				aliases);
			this.CreatedTag.Value = createdTag;
			this.Result.Value = DialogResult.Confirmed;
			return createdTag;
		} finally {
			this._isCreating = false;
		}
	}

	/// <summary>
	/// 入力内容で新しいタグカテゴリーを作成して選択し、入力欄を空に戻します。
	/// </summary>
	/// <returns>作成されたタグカテゴリー。名前が空の場合と、前の作成がまだ終わっていない場合は <c>null</c>。</returns>
	public async Task<ITagCategoryModel?> CreateTagCategoryAsync() {
		var name = this.NewCategoryName.Value.Trim();
		if (name.Length == 0 || this._isCreating) {
			return null;
		}

		this._isCreating = true;
		try {
			var category = await this._tagsManager.CreateTagCategoryAsync(name, this.NewCategoryDetail.Value.Trim());
			this.SelectedCategory.Value = category;
			this.NewCategoryName.Value = string.Empty;
			this.NewCategoryDetail.Value = string.Empty;
			return category;
		} finally {
			this._isCreating = false;
		}
	}

	/// <inheritdoc/>
	/// <remarks>新規作成ダイアログでは作成ボタン押下時にまとめて保存するため、変更時には何もしません。</remarks>
	public void NotifyTagAliasChanged() {
	}

	/// <inheritdoc/>
	protected override void Dispose(bool disposing) {
		if (disposing) {
			// 別名モデルは作成時に内容がコピーされるため、ダイアログと一緒に破棄してよい
			foreach (var alias in this._tagAliases) {
				alias.Model.Dispose();
				alias.Dispose();
			}
			this._tagAliases.Clear();
		}
		base.Dispose(disposing);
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