using MediaDeck.Common.Base;
using MediaDeck.Common.Extensions;
using MediaDeck.Composition.Interfaces.Tags;
using MediaDeck.Core.Models.Tags;

namespace MediaDeck.ViewModels.Tags;

/// <summary>
/// タグカテゴリーの ViewModel クラス。
/// </summary>
public class TagCategoryViewModel : ViewModelBase {
	/// <summary>
	/// 木表示で 1 階層下がるごとの字下げ幅
	/// </summary>
	public const double TreeIndentWidth = 16;

	private readonly ITagsManager _tagsManager;
	private readonly ObservableList<TagViewModel> _treeTags = [];
	private bool _isRebuildingTree;

	/// <summary>
	/// <see cref="TagCategoryViewModel"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="tagCategory">タグカテゴリーモデル</param>
	/// <param name="tagsManager">タグマネージャー</param>
	/// <param name="tagModelFactory">タグモデルファクトリー</param>
	/// <param name="onTagMoved">配下タグが他カテゴリへ移動した際のコールバック</param>
	public TagCategoryViewModel(
		ITagCategoryModel tagCategory,
		ITagsManager tagsManager,
		ITagModelFactory tagModelFactory,
		Action<ITagModel>? onTagMoved = null) {
		this._tagsManager = tagsManager;
		this.Model = tagCategory;

		this.SelectedTag = new BindableReactiveProperty<TagViewModel?>().AddTo(this.CompositeDisposable);
		this.TagCategoryName = new BindableReactiveProperty<string>(tagCategory.TagCategoryName).AddTo(this.CompositeDisposable);
		this.Detail = new BindableReactiveProperty<string>(tagCategory.Detail).AddTo(this.CompositeDisposable);
		this.FilterText = new BindableReactiveProperty<string>(string.Empty).AddTo(this.CompositeDisposable);

		this.Tags = tagCategory.Tags.CreateViewWithDisposal(x => new TagViewModel(this, x, tagsManager, tagModelFactory, onTagMoved)).AddTo(this.CompositeDisposable);
		this.FilteredTags = this._treeTags.ToNotifyCollectionChanged(SynchronizationContextCollectionEventDispatcher.Current).AddTo(this.CompositeDisposable);
		this.RebuildTree();

		// タグの追加・削除・フィルター変更や親子関係の変更があれば、親の直後に子が続く木の順に並べ直す
		this.Tags.ViewChanged += this.OnTagsViewChanged;
		Disposable.Create(() => this.Tags.ViewChanged -= this.OnTagsViewChanged).AddTo(this.CompositeDisposable);
		// 祖先のパス表示に使うタグ名の変更も反映する（並び順が変わらなければリストは作り直さない）
		tagsManager.TagHierarchyChanged
			.Merge(tagsManager.TagChanged.ToUnit())
			.ObserveOnCurrentSynchronizationContext()
			.Subscribe(_ => this.RebuildTree())
			.AddTo(this.CompositeDisposable);

		this.FilterText.ThrottleLast(TimeSpan.FromMilliseconds(300))
			.ObserveOnCurrentSynchronizationContext()
			.Subscribe(_ => {
				this.RefreshTagCandidateFilter();
			}).AddTo(this.CompositeDisposable);

		// 統合先のタグは、エイリアスが増えて絞り込みに一致するようになることがある
		tagsManager.TagMerged?
			.Where(x => x.Target.TagCategoryId == tagCategory.TagCategoryId && this.FilterText.Value.Length > 0)
			.Subscribe(_ => this.RefreshTagCandidateFilter())
			.AddTo(this.CompositeDisposable);

		tagCategory.Changed?.Subscribe(_ => {
			this.SyncFromModel();
		}).AddTo(this.CompositeDisposable);
	}

	/// <summary>
	/// タグカテゴリーモデルを取得します。
	/// </summary>
	public ITagCategoryModel Model {
		get;
	}

	/// <summary>
	/// タグカテゴリーIDを取得します。
	/// </summary>
	public int? TagCategoryId {
		get {
			return this.Model.TagCategoryId;
		}
	}

	/// <summary>
	/// カテゴリー配下のタグビューを取得します。
	/// </summary>
	public ISynchronizedView<ITagModel, TagViewModel> Tags {
		get;
	}

	/// <summary>
	/// このカテゴリが削除可能かどうか（システム定義の未分類カテゴリ以外は削除可能）
	/// </summary>
	public bool IsDeletable {
		get {
			return this.Model != this._tagsManager.NoCategory;
		}
	}

	/// <summary>
	/// このカテゴリが編集可能かどうか（システム定義の未分類カテゴリ以外は編集可能）
	/// </summary>
	public bool IsEditable {
		get {
			return this.Model != this._tagsManager.NoCategory;
		}
	}

	/// <summary>
	/// フィルタリング済みのタグを、親の直後に子が続く木の順に並べたリストを取得します。
	/// </summary>
	public INotifyCollectionChangedSynchronizedViewList<TagViewModel> FilteredTags {
		get;
	}

	/// <summary>
	/// 選択されているタグ
	/// </summary>
	public BindableReactiveProperty<TagViewModel?> SelectedTag {
		get;
	}

	/// <summary>
	/// タグカテゴリー名を取得します。
	/// </summary>
	public BindableReactiveProperty<string> TagCategoryName {
		get;
	}

	/// <summary>
	/// タグカテゴリーの説明を取得します。
	/// </summary>
	public BindableReactiveProperty<string> Detail {
		get;
	}

	/// <summary>
	/// タグ検索フィルター文字列を取得します。
	/// </summary>
	public BindableReactiveProperty<string> FilterText {
		get;
	}

	private void SyncFromModel() {
		if (this.TagCategoryName.Value != this.Model.TagCategoryName) {
			this.TagCategoryName.Value = this.Model.TagCategoryName;
		}
		if (this.Detail.Value != this.Model.Detail) {
			this.Detail.Value = this.Model.Detail;
		}
	}

	private void OnTagsViewChanged(in SynchronizedViewChangedEventArgs<ITagModel, TagViewModel> e) {
		this.RebuildTree();
	}

	/// <summary>
	/// 表示中のタグを木の順に並べ直し、字下げと親のパス表示を更新します。並び順が変わらない場合はリストを作り直しません。
	/// </summary>
	public void RebuildTree() {
		if (this._isRebuildingTree || this.DisposeState != DisposeState.NotDisposed) {
			return;
		}
		this._isRebuildingTree = true;
		try {
			var visible = this.Tags.Filtered.Select(x => x.View).ToArray();
			var ordered = TagHierarchy.OrderAsTree(visible, x => x.Model.TagId, x => x.Model.ParentTagId);
			foreach (var (tagVm, depth) in ordered) {
				tagVm.UpdateTreePosition(depth, depth == 0 ? this.BuildParentPathText(tagVm.Model) : null);
			}

			if (!ordered.Select(x => x.Item).SequenceEqual(this._treeTags)) {
				// リストを作り直すと一覧の選択が外れるため、選択中のタグを戻す
				var selected = this.SelectedTag.Value;
				this._treeTags.Clear();
				this._treeTags.AddRange(ordered.Select(x => x.Item));
				if (selected != null && this._treeTags.Contains(selected)) {
					this.SelectedTag.Value = selected;
				}
			}
		} finally {
			this._isRebuildingTree = false;
		}
	}

	/// <summary>
	/// 最上位に表示するタグの親が一覧の外（別カテゴリや絞り込みで非表示）にある場合に、祖先のパス（「動物 › 哺乳類」）を作ります。
	/// </summary>
	private string? BuildParentPathText(ITagModel tag) {
		if (tag.ParentTagId == null) {
			return null;
		}
		var ancestors = this._tagsManager.GetAncestorTags(tag);
		return ancestors.Count == 0 ? null : string.Join(" › ", ancestors.Reverse().Select(x => x.TagName));
	}

	private void RefreshTagCandidateFilter() {
		this.Tags.AttachFilter((tag, tagVm) => {
			var text = this.FilterText.Value ?? "";
			if (text.Length == 0) {
				tagVm.RepresentativeText.Value = null;
				return true;
			}
			var result = tag.MatchesFilter(text, out var repText);
			tagVm.RepresentativeText.Value = repText;
			return result;
		});
		this.RebuildTree();
	}
}