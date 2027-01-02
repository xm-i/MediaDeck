using MediaDeck.Common.Base;
using MediaDeck.Common.Extensions;
using MediaDeck.Composition.Interfaces;
using MediaDeck.Composition.Interfaces.MediaItemTypes.Models;
using MediaDeck.Composition.Interfaces.Notifications;
using MediaDeck.Composition.Interfaces.Services;
using MediaDeck.Composition.Interfaces.Tags;
using MediaDeck.Core.Models.Files;
using MediaDeck.Core.Models.Files.SearchConditions;
using MediaDeck.Core.Models.Tags;
using MediaDeck.Core.Primitives;
using MediaDeck.ViewModels.Panes.ViewerPanes;
using MediaDeck.ViewModels.Tags;

namespace MediaDeck.ViewModels.Panes.DetailPanes;

/// <summary>
/// 新規タグ作成リクエストのコンテキスト情報。
/// </summary>
/// <param name="TagName">要求されたタグ名</param>
/// <param name="SelectedCategory">選択されたカテゴリ</param>
public record NewTagRequestedContext(string TagName, ITagCategoryModel? SelectedCategory);

/// <summary>
/// タグ詳細ペイン（タグ付与・サジェスト・タグ検索等）の ViewModel。
/// </summary>
[Inject(InjectServiceLifetime.Scoped)]
public class TagsDetailViewModel : ViewModelBase {
	/// <summary>
	/// 新規タグダイアログの表示リクエスト
	/// </summary>
	public Subject<NewTagRequestedContext> NewTagRequested {
		get;
	} = new();

	/// <summary>
	/// タグ管理画面を開くリクエスト
	/// </summary>
	public Subject<TagViewModel> OpenTagManagerRequested {
		get;
	} = new();

	private readonly TagsDetailModel _model;
	private readonly ISearchConditionNotificationDispatcher _searchConditionNotificationDispatcher;
	private readonly IStringProvider _stringProvider;
	private readonly ObservableList<TagDetailGroupViewModel> _tagGroups = [];

	/// <summary>
	/// タグモデルファクトリ
	/// </summary>
	public ITagModelFactory TagModelFactory {
		get;
	}

	/// <summary>
	/// 対象ファイル群
	/// </summary>
	public BindableReactiveProperty<IMediaItemModel[]?> TargetFiles {
		get;
	} = new();

	private IMediaItemModel[] TargetFileModels {
		get {
			return this.TargetFiles.Value ?? Array.Empty<IMediaItemModel>();
		}
	}

	/// <summary>
	/// 入力中のテキスト
	/// </summary>
	public BindableReactiveProperty<string> Text {
		get;
	} = new(string.Empty);

	/// <summary>
	/// タグ候補一覧（ビュー）
	/// </summary>
	public ISynchronizedView<ITagModel, TagViewModel> TagCandidates {
		get;
	}

	/// <summary>
	/// フィルタリング済みタグ候補コレクション
	/// </summary>
	public INotifyCollectionChangedSynchronizedViewList<TagViewModel> FilteredTagCandidates {
		get;
	}

	/// <summary>
	/// タグ候補フィルタ更新コマンド
	/// </summary>
	public ReactiveCommand RefreshFilteredTagCandidatesCommand {
		get;
	} = new();

	/// <summary>
	/// 付与済みタグ一覧
	/// </summary>
	public INotifyCollectionChangedSynchronizedViewList<ValueCountPair<TagViewModel>> Tags {
		get;
	}

	/// <summary>
	/// カテゴリ別にグループ化された付与済みタグ一覧
	/// </summary>
	public INotifyCollectionChangedSynchronizedViewList<TagDetailGroupViewModel> TagGroups {
		get;
	}

	/// <summary>
	/// 付与済みタグが1件以上存在するかどうかを取得します。
	/// </summary>
	public BindableReactiveProperty<bool> HasTags {
		get;
	}

	/// <summary>
	/// 付与済みタグの合計件数を取得します。
	/// </summary>
	public BindableReactiveProperty<int> TotalTagCount {
		get;
	}

	/// <summary>
	/// このタブの検索条件の ViewModel（今の条件に足すときの、追加先の行の選択に使う）
	/// </summary>
	public SearchConditionManagerViewModel? SearchConditionManagerViewModel {
		get;
	}

	/// <summary>
	/// タグ名コピーコマンド
	/// </summary>
	public ReactiveCommand<ValueCountPair<TagViewModel>> CopyTagNameCommand {
		get;
	} = new();

	/// <summary>
	/// タグ管理画面を開くコマンド
	/// </summary>
	public ReactiveCommand<ValueCountPair<TagViewModel>> OpenTagManagerCommand {
		get;
	} = new();

	/// <summary>
	/// タグ削除コマンド
	/// </summary>
	public ReactiveCommand<ValueCountPair<TagViewModel>> RemoveTagCommand {
		get;
	} = new();

	/// <summary>
	/// 入力テキストに基づくタグ追加コマンド
	/// </summary>
	public ReactiveCommand AddTagCommand {
		get;
	} = new();

	/// <summary>
	/// 指定タグの追加コマンド
	/// </summary>
	public ReactiveCommand<TagViewModel> AddSpecificTagCommand {
		get;
	} = new();

	/// <summary>
	/// <see cref="TagsDetailViewModel"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="model">タグ詳細モデル</param>
	/// <param name="searchConditionNotificationDispatcher">検索条件通知ディスパッチャー</param>
	/// <param name="tagModelFactory">タグモデルファクトリー</param>
	/// <param name="clipboardService">クリップボードサービス</param>
	/// <param name="stringProvider">文字列リソースプロバイダー</param>
	/// <param name="searchConditionManagerViewModel">このタブの検索条件の ViewModel</param>
	public TagsDetailViewModel(
		TagsDetailModel model,
		ISearchConditionNotificationDispatcher searchConditionNotificationDispatcher,
		ITagModelFactory tagModelFactory,
		IClipboardService clipboardService,
		IStringProvider stringProvider,
		SearchConditionManagerViewModel? searchConditionManagerViewModel = null) {
		this._model = model.AddTo(this.CompositeDisposable);
		this._searchConditionNotificationDispatcher = searchConditionNotificationDispatcher;
		this.SearchConditionManagerViewModel = searchConditionManagerViewModel;
		this._stringProvider = stringProvider;
		this.TagModelFactory = tagModelFactory;
		this.TargetFiles.AddTo(this.CompositeDisposable);
		this.Text.AddTo(this.CompositeDisposable);
		this.HasTags = new BindableReactiveProperty<bool>(false).AddTo(this.CompositeDisposable);
		this.TotalTagCount = new BindableReactiveProperty<int>(0).AddTo(this.CompositeDisposable);
		this.NewTagRequested.AddTo(this.CompositeDisposable);
		this.OpenTagManagerRequested.AddTo(this.CompositeDisposable);
		this.RefreshFilteredTagCandidatesCommand.AddTo(this.CompositeDisposable);
		this.CopyTagNameCommand.AddTo(this.CompositeDisposable);
		this.OpenTagManagerCommand.AddTo(this.CompositeDisposable);
		this.RemoveTagCommand.AddTo(this.CompositeDisposable);
		this.AddTagCommand.AddTo(this.CompositeDisposable);
		this.AddSpecificTagCommand.AddTo(this.CompositeDisposable);

		this.TagCandidates = model.TagModels
			.CreateViewWithDisposal(x => new TagViewModel(null, x, model.TagsManager, tagModelFactory))
			.AddTo(this.CompositeDisposable);
		this.FilteredTagCandidates = this.TagCandidates
			.ToNotifyCollectionChanged(SynchronizationContextCollectionEventDispatcher.Current)
			.AddTo(this.CompositeDisposable);

		this.Tags = model.Tags
			.CreateViewWithDisposal(x => new ValueCountPair<TagViewModel>(new TagViewModel(null, x.Value, model.TagsManager, tagModelFactory), x.Count))
			.ToNotifyCollectionChangedWithDisposal(SynchronizationContextCollectionEventDispatcher.Current)
			.AddTo(this.CompositeDisposable);

		this.TagGroups = this._tagGroups
			.ToNotifyCollectionChanged(SynchronizationContextCollectionEventDispatcher.Current)
			.AddTo(this.CompositeDisposable);

		this.TargetFiles
			.Subscribe(_ => this._model.Refresh(this.TargetFileModels))
			.AddTo(this.CompositeDisposable);

		this._model.Refreshed
			.Subscribe(_ => this.RebuildTagGroups())
			.AddTo(this.CompositeDisposable);

		this.RefreshFilteredTagCandidatesCommand.Subscribe(_ => this.RefreshTagCandidateFilter())
			.AddTo(this.CompositeDisposable);

		this.RemoveTagCommand.SubscribeAwait(async (x, ct) => {
			await model.RemoveTagAsync(this.TargetFileModels, x.Value.Model.TagId);
		}, AwaitOperation.Drop).AddTo(this.CompositeDisposable);

		this.AddTagCommand.SubscribeAwait(async (_, ct) => {
			if (string.IsNullOrEmpty(this.Text.Value)) {
				return;
			}

			var tag = await model.FindTagByNameAsync(this.Text.Value);
			if (tag is null) {
				var defaultCategory = model.TagCategories.Count > 0 ? model.TagCategories[0] : null;
				this.NewTagRequested.OnNext(new NewTagRequestedContext(this.Text.Value, defaultCategory));
				return;
			}

			await model.AddTagAsync(this.TargetFileModels, tag);
			this.Text.Value = string.Empty;
		}, AwaitOperation.Drop).AddTo(this.CompositeDisposable);

		this.AddSpecificTagCommand.SubscribeAwait(async (tagViewModel, ct) => {
			await model.AddTagAsync(this.TargetFileModels, tagViewModel.Model);
			this.Text.Value = string.Empty;
		}, AwaitOperation.Drop).AddTo(this.CompositeDisposable);

		this.CopyTagNameCommand.Subscribe(x => {
			if (x.Value is { TagName.Value: { Length: > 0 } tagName }) {
				clipboardService.SetText(tagName);
			}
		}).AddTo(this.CompositeDisposable);

		this.OpenTagManagerCommand.Subscribe(x => {
			this.OpenTagManagerRequested.OnNext(x.Value);
		}).AddTo(this.CompositeDisposable);

		this.RebuildTagGroups();
	}

	/// <summary>
	/// タグマネージャーを取得します。
	/// </summary>
	public ITagsManager GetTagsManager() {
		return this._model.TagsManager;
	}

	/// <summary>
	/// 指定したタグが付いたファイルを検索します。
	/// </summary>
	/// <param name="tag">検索するタグ。</param>
	/// <param name="addTo">今の条件に足すときの追加先。<c>null</c> の場合は、今の条件をすべて外してこのタグだけで検索します。</param>
	public void SearchByTag(TagViewModel tag, SearchConditionRowTarget? addTo = null) {
		ArgumentNullException.ThrowIfNull(tag);
		this._searchConditionNotificationDispatcher.UpdateRequest.OnNext(conditions => SearchConditionRows.ApplyValue(
			conditions,
			addTo,
			() => [new TagSearchCondition(this._model.TagsManager) { TagId = tag.Model.TagId }]));
	}

	/// <summary>
	/// 入力欄のテキストを空に戻します。
	/// </summary>
	public void ClearInput() {
		this.Text.Value = string.Empty;
	}

	/// <summary>
	/// 新規タグ作成時のコールバック処理。
	/// </summary>
	/// <param name="tag">作成されたタグ</param>
	public async Task OnNewTagCreated(ITagModel tag) {
		await this._model.AddTagAsync(this.TargetFileModels, tag);
		this.Text.Value = string.Empty;
	}

	private void RefreshTagCandidateFilter() {
		this.TagCandidates.AttachFilter((m, vm) => {
			var result = m.MatchesFilter(this.Text.Value, out var representativeText);
			vm.RepresentativeText.Value = representativeText ?? string.Empty;
			return result;
		});
	}

	/// <summary>
	/// モデルのタグ一覧からカテゴリ別の表示グループを再構築します。
	/// </summary>
	private void RebuildTagGroups() {
		var oldGroups = this._tagGroups.ToArray();
		this._tagGroups.Clear();
		foreach (var oldGroup in oldGroups) {
			oldGroup.Dispose();
		}

		var targetFileCount = this._model.TargetFileCount;
		var newGroups = new List<TagDetailGroupViewModel>();

		foreach (var group in this._model.Tags.GroupBy(x => x.Value.TagCategory?.TagCategoryId)) {
			var category = group.First().Value.TagCategory;
			var colorIndex = TagDetailGroupViewModel.ResolveColorIndex(category?.TagCategoryId);
			var categoryName = TagDetailGroupViewModel.ResolveCategoryName(category, this._stringProvider);

			var items = group
				.Select(pair => {
					var tagVm = new TagViewModel(null, pair.Value, this._model.TagsManager, this.TagModelFactory);
					return new TagDetailItemViewModel(
						new ValueCountPair<TagViewModel>(tagVm, pair.Count),
						targetFileCount,
						colorIndex,
						categoryName,
						this._stringProvider);
				})
				.ToArray();

			newGroups.Add(new TagDetailGroupViewModel(category, items, this._stringProvider));
		}

		if (newGroups.Count > 0) {
			this._tagGroups.AddRange(newGroups);
		}

		this.TotalTagCount.Value = this._model.Tags.Count;
		this.HasTags.Value = this._model.Tags.Count > 0;
	}

	/// <inheritdoc/>
	protected override void Dispose(bool disposing) {
		if (disposing) {
			var oldGroups = this._tagGroups.ToArray();
			this._tagGroups.Clear();
			foreach (var oldGroup in oldGroups) {
				oldGroup.Dispose();
			}
		}

		base.Dispose(disposing);
	}
}