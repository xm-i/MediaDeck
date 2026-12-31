using MediaDeck.Common.Base;
using MediaDeck.Common.Extensions;
using MediaDeck.Composition.Interfaces.MediaItemTypes.Models;
using MediaDeck.Composition.Interfaces.Tags;
using MediaDeck.Core.Models.Tags;
using MediaDeck.Core.Primitives;

namespace MediaDeck.Core.Models.Files;

/// <summary>
/// タグ詳細（タグ付与・削除・集計・タグ候補サジェスト用モデル取得）のビジネスロジックを管理するモデル。
/// </summary>
[Inject(InjectServiceLifetime.Scoped)]
public class TagsDetailModel : ModelBase {
	private readonly SerialDisposable _propertyChangedSubscription = new();
	private readonly ITagsManager _tagsManager;
	private readonly ObservableList<ValueCountPair<ITagModel>> _tags = [];
	private readonly Subject<Unit> _refreshed;
	private IMediaItemModel[] _currentFiles = [];

	/// <summary>
	/// タグリスト
	/// </summary>
	public ObservableList<ValueCountPair<ITagModel>> Tags {
		get {
			return this._tags;
		}
	}

	/// <summary>
	/// タグ一覧の再計算完了通知ストリーム
	/// </summary>
	public Observable<Unit> Refreshed {
		get {
			return this._refreshed.AsObservable();
		}
	}

	/// <summary>
	/// 現在選択中の対象ファイル総数
	/// </summary>
	public int TargetFileCount {
		get;
		private set;
	}

	/// <summary>
	/// TagsManagerへのアクセス
	/// </summary>
	public ITagsManager TagsManager {
		get {
			return this._tagsManager;
		}
	}

	/// <summary>
	/// タグカテゴリ一覧
	/// </summary>
	public IReadOnlyObservableList<ITagCategoryModel> TagCategories {
		get {
			return this._tagsManager.TagCategories;
		}
	}

	/// <summary>
	/// タグ候補一覧
	/// </summary>
	public IReadOnlyObservableList<ITagModel> TagModels {
		get {
			return this._tagsManager.Tags;
		}
	}

	/// <summary>
	/// <see cref="TagsDetailModel"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="tagsManager">タグマネージャー</param>
	public TagsDetailModel(ITagsManager tagsManager) {
		this._tagsManager = tagsManager;
		this._refreshed = new Subject<Unit>().AddTo(this.CompositeDisposable);
		this._propertyChangedSubscription.AddTo(this.CompositeDisposable);

		this._tagsManager.Tags.ObserveRemove()
			.Subscribe(removeEvent => {
				var removedTagId = removeEvent.Value.TagId;
				var updated = false;
				foreach (var file in this._currentFiles) {
					if (file.Tags.RemoveAll(t => t.TagId == removedTagId) > 0) {
						updated = true;
					}
				}
				if (updated) {
					this.RefreshCore();
				}
			})
			.AddTo(this.CompositeDisposable);

		// 統合されたタグは、削除されたものとして取り除かれる前に、統合先のタグに付け替える
		this._tagsManager.TagMerged?
			.Where(x => this._currentFiles.Any(file => file.Tags.Contains(x.Source)))
			.Subscribe(_ => this.RefreshCore())
			.AddTo(this.CompositeDisposable);

		if (this._tagsManager.TagChanged is { } tagChanged) {
			tagChanged
				.Subscribe(changedTag => {
					if (this._currentFiles.Any(file => file.Tags.Any(t => t.TagId == changedTag.TagId))) {
						this.RefreshCore();
					}
				})
				.AddTo(this.CompositeDisposable);
		}

		if (this._tagsManager.TagCategoryChanged is { } tagCategoryChanged) {
			tagCategoryChanged
				.Subscribe(changedCategory => {
					if (this._currentFiles.Any(file => file.Tags.Any(t => t.TagCategory == changedCategory))) {
						this.RefreshCore();
					}
				})
				.AddTo(this.CompositeDisposable);
		}
	}

	/// <summary>
	/// タグリストを再計算して更新します。
	/// 複数選択時は個別ファイルの変更通知を購読せず、タグ操作や一括更新完了時の再計算で更新します。
	/// </summary>
	/// <param name="files">対象ファイル群</param>
	public void Refresh(IMediaItemModel[] files) {
		this._currentFiles = files;
		this._propertyChangedSubscription.Disposable = files is [var single] && single.Changed is { } changed
			? changed
				.CoalesceOnCurrentContext()
				.Subscribe(_ => this.RefreshCore())
			: null;
		this.RefreshCore();
	}

	/// <summary>
	/// 現在保持している対象ファイル群からタグ一覧を再計算します（購読は張り直しません）。
	/// </summary>
	private void RefreshCore() {
		var files = this._currentFiles;
		this.TargetFileCount = files.Length;
		// 選択していない間に統合や削除で消えたタグは、読み込み済みのファイルに残っているため、ここで統合先のタグに付け替えるか取り除く
		foreach (var file in files) {
			file.Tags.ReplaceMergedTags();
			file.Tags.RemoveAll(x => x.DisposeState != DisposeState.NotDisposed);
		}
		this._tags.Clear();
		if (files.Length > 0) {
			this._tags.AddRange(files
				.SelectMany(x => x.Tags)
				.GroupBy(x => x.TagId)
				.Select(x => new ValueCountPair<ITagModel>(x.First(), x.Count()))
				.OrderBy(x => x.Value.TagCategory?.TagCategoryId is null ? 1 : 0)
				.ThenBy(x => x.Value.TagCategory?.TagCategoryId ?? int.MaxValue)
				.ThenByDescending(x => x.Count)
				.ThenByDescending(x => x.Value.UsageCount?.Value ?? 0)
				.ThenBy(x => x.Value.TagName ?? string.Empty, StringComparer.CurrentCultureIgnoreCase)
				.ThenBy(x => x.Value.TagId));
		}

		this._refreshed.OnNext(Unit.Default);
	}

	/// <summary>
	/// ファイル群にタグを追加し、現在の選択のタグ一覧を再計算します。
	/// </summary>
	/// <param name="files">対象ファイル群</param>
	/// <param name="tag">追加するタグ</param>
	public async Task AddTagAsync(IMediaItemModel[] files, ITagModel tag) {
		await this._tagsManager.AddTagAsync(files, tag);
		// 待機中に選択が変わっていても、表示は操作対象ではなく現在の選択に合わせる
		this.RefreshCore();
	}

	/// <summary>
	/// ファイル群からタグを削除し、現在の選択のタグ一覧を再計算します。
	/// </summary>
	/// <param name="files">対象ファイル群</param>
	/// <param name="tagId">削除するタグID</param>
	public async Task RemoveTagAsync(IMediaItemModel[] files, int tagId) {
		await this._tagsManager.RemoveTagAsync(files, tagId);
		// 待機中に選択が変わっていても、表示は操作対象ではなく現在の選択に合わせる
		this.RefreshCore();
	}

	/// <summary>
	/// タグを名前で検索します。
	/// </summary>
	/// <param name="tagName">タグ名</param>
	/// <returns>見つかったタグモデル。見つからない場合は null</returns>
	public Task<ITagModel?> FindTagByNameAsync(string tagName) {
		return this._tagsManager.FindTagByNameAsync(tagName);
	}
}