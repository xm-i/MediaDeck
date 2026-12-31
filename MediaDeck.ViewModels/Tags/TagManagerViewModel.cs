using MediaDeck.Common.Base;
using MediaDeck.Common.Extensions;
using MediaDeck.Composition.Interfaces;
using MediaDeck.Composition.Interfaces.Tags;

namespace MediaDeck.ViewModels.Tags;

/// <summary>
/// タグ管理画面の ViewModel クラス。
/// </summary>
[Inject(InjectServiceLifetime.Transient)]
public class TagManagerViewModel : ViewModelBase {
	/// <summary>
	/// <see cref="TagManagerViewModel"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="tagsManager">タグマネージャー</param>
	/// <param name="tagModelFactory">タグモデルファクトリー</param>
	/// <param name="stringProvider">新しいタグの仮の名前を取得するための文字列プロバイダー</param>
	public TagManagerViewModel(ITagsManager tagsManager, ITagModelFactory tagModelFactory, IStringProvider stringProvider) {
		this.SelectedTagCategory = new BindableReactiveProperty<TagCategoryViewModel?>().AddTo(this.CompositeDisposable);
		this.CanEditSelectedCategory = this.SelectedTagCategory
			.Select(x => x is { IsEditable: true })
			.ToBindableReactiveProperty(false)
			.AddTo(this.CompositeDisposable);
		this.AddTagCategoryRequested = new Subject<Unit>().AddTo(this.CompositeDisposable);
		this.EditTagCategoryRequested = new Subject<TagCategoryViewModel>().AddTo(this.CompositeDisposable);
		this.LoadCommand = new ReactiveCommand().AddTo(this.CompositeDisposable);
		this.AddTagCategoryCommand = new ReactiveCommand().AddTo(this.CompositeDisposable);
		this.EditTagCategoryCommand = new ReactiveCommand<TagCategoryViewModel?>().AddTo(this.CompositeDisposable);
		this.DeleteTagCategoryCommand = new ReactiveCommand<TagCategoryViewModel?>().AddTo(this.CompositeDisposable);
		this.AddTagCommand = new ReactiveCommand().AddTo(this.CompositeDisposable);
		this.DeleteTagCommand = new ReactiveCommand().AddTo(this.CompositeDisposable);

		var tagCategoriesView = tagsManager.TagCategories
			.CreateViewWithDisposal(x => new TagCategoryViewModel(x, tagsManager, tagModelFactory, movedTag => this.SelectTag(movedTag.TagId)))
			.AddTo(this.CompositeDisposable);
		this.TagCategories = tagCategoriesView
			.ToNotifyCollectionChangedWithDisposal(SynchronizationContextCollectionEventDispatcher.Current)
			.AddTo(this.CompositeDisposable);

		this.AddTagCategoryCommand.Subscribe(_ => {
			this.AddTagCategoryRequested.OnNext(Unit.Default);
		}).AddTo(this.CompositeDisposable);

		this.EditTagCategoryCommand.Subscribe(parameter => {
			var target = parameter ?? this.SelectedTagCategory.Value;
			if (target is { IsEditable: true }) {
				this.EditTagCategoryRequested.OnNext(target);
			}
		}).AddTo(this.CompositeDisposable);

		this.DeleteTagCategoryCommand.SubscribeAwait(async (parameter, ct) => {
			var category = parameter ?? this.SelectedTagCategory.Value;
			if (category is { IsDeletable: true }) {
				var wasSelected = this.SelectedTagCategory.Value == category;
				await tagsManager.DeleteTagCategoryAsync(category.Model);
				if (wasSelected) {
					this.SelectedTagCategory.Value = null;
				}
			}
		}, AwaitOperation.Drop).AddTo(this.CompositeDisposable);

		this.AddTagCommand.SubscribeAwait(async (_, ct) => {
			var targetCategory = this.SelectedTagCategory.Value?.Model ?? tagsManager.NoCategory;
			// タグ名は一意である必要があるため、空ではなく重複しない仮の名前で作成する
			var createdTag = await tagsManager.CreateTagImmediatelyAsync(
				targetCategory.TagCategoryId,
				tagsManager.CreateUniqueTagName(stringProvider.GetString("TagManager_NewTagName")),
				null,
				string.Empty,
				[]);
			if (createdTag != null) {
				this.SelectTag(createdTag.TagId);
			}
		}, AwaitOperation.Drop).AddTo(this.CompositeDisposable);

		this.DeleteTagCommand.SubscribeAwait(async (_, ct) => {
			var category = this.SelectedTagCategory.Value;
			var tag = category?.SelectedTag.Value;
			if (tag != null) {
				await tagsManager.DeleteTagAsync(tag.Model);
				category!.SelectedTag.Value = null;
			}
		}, AwaitOperation.Drop).AddTo(this.CompositeDisposable);

		// 統合されて消えるタグを、選択したままにしない
		tagsManager.TagMerged?.Subscribe(x => {
			foreach (var category in this.TagCategories.Where(c => c.SelectedTag.Value?.Model == x.Source)) {
				category.SelectedTag.Value = null;
			}
		}).AddTo(this.CompositeDisposable);

		this.LoadCommand.SubscribeAwait(async (_, ct) => {
			await tagsManager.InitializeAsync();
		}, AwaitOperation.Drop).AddTo(this.CompositeDisposable);
	}

	/// <summary>
	/// タグカテゴリーの一覧を取得します。
	/// </summary>
	public INotifyCollectionChangedSynchronizedViewList<TagCategoryViewModel> TagCategories {
		get;
	}

	/// <summary>
	/// 選択されているタグカテゴリー
	/// </summary>
	public BindableReactiveProperty<TagCategoryViewModel?> SelectedTagCategory {
		get;
	}

	/// <summary>
	/// 選択中のタグカテゴリーが編集・削除可能かどうかを取得します。
	/// </summary>
	public BindableReactiveProperty<bool> CanEditSelectedCategory {
		get;
	}

	/// <summary>
	/// タグカテゴリー新規追加ダイアログの表示リクエストを取得します。
	/// </summary>
	public Subject<Unit> AddTagCategoryRequested {
		get;
	}

	/// <summary>
	/// タグカテゴリー編集ダイアログの表示リクエストを取得します。
	/// </summary>
	public Subject<TagCategoryViewModel> EditTagCategoryRequested {
		get;
	}

	/// <summary>
	/// データを読み込むコマンドを取得します。
	/// </summary>
	public ReactiveCommand LoadCommand {
		get;
	}

	/// <summary>
	/// タグカテゴリーを追加するコマンドを取得します。
	/// </summary>
	public ReactiveCommand AddTagCategoryCommand {
		get;
	}

	/// <summary>
	/// タグカテゴリーを編集するコマンドを取得します。
	/// </summary>
	public ReactiveCommand<TagCategoryViewModel?> EditTagCategoryCommand {
		get;
	}

	/// <summary>
	/// タグカテゴリーを削除するコマンドを取得します。
	/// </summary>
	public ReactiveCommand<TagCategoryViewModel?> DeleteTagCategoryCommand {
		get;
	}

	/// <summary>
	/// 新規タグを追加するコマンドを取得します。
	/// </summary>
	public ReactiveCommand AddTagCommand {
		get;
	}

	/// <summary>
	/// 選択中のタグを削除するコマンドを取得します。
	/// </summary>
	public ReactiveCommand DeleteTagCommand {
		get;
	}

	/// <summary>
	/// 指定したタグカテゴリーを選択状態にします。
	/// </summary>
	/// <param name="category">選択するタグカテゴリーモデル</param>
	public void SelectTagCategory(ITagCategoryModel category) {
		var categoryVm = this.TagCategories.FirstOrDefault(x => x.Model == category);
		if (categoryVm != null) {
			this.SelectedTagCategory.Value = categoryVm;
		}
	}

	/// <summary>
	/// 指定したIDのタグカテゴリーを選択状態にします。
	/// </summary>
	/// <param name="categoryId">選択するタグカテゴリーのID（未分類カテゴリの場合は <c>null</c>）</param>
	public void SelectTagCategory(int? categoryId) {
		var categoryVm = this.TagCategories.FirstOrDefault(x => x.TagCategoryId == categoryId);
		if (categoryVm != null) {
			this.SelectedTagCategory.Value = categoryVm;
		}
	}

	/// <summary>
	/// 指定したIDのタグを選択状態にします。
	/// </summary>
	/// <param name="tagId">選択するタグのID</param>
	public void SelectTag(int tagId) {
		foreach (var category in this.TagCategories) {
			var tagVm = category.Tags.FirstOrDefault(t => t.Model.TagId == tagId);
			if (tagVm != null) {
				this.SelectedTagCategory.Value = category;
				category.SelectedTag.Value = tagVm;
				return;
			}
		}
	}
}