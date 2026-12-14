using MediaDeck.Common.Base;
using MediaDeck.Common.Extensions;
using MediaDeck.Composition.Interfaces.Tags;
using MediaDeck.Core.Models.Tags;

namespace MediaDeck.ViewModels.Tags;

/// <summary>
/// タグの ViewModel クラス。
/// </summary>
[Inject(InjectServiceLifetime.Transient)]
public class TagViewModel : ViewModelBase, ITagAliasOwner {
	private readonly ITagsManager _tagsManager;
	private readonly TagCategoryViewModel? _parentCategory;
	private readonly Action<ITagModel>? _onTagMoved;
	private readonly ObservableList<TagAliasViewModel> _tagAliases = [];
	private readonly Subject<Unit> _saveTrigger;
	private bool _isSyncingFromModel;
	private bool _hasUnsavedChanges;

	/// <summary>
	/// <see cref="TagViewModel"/> の新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="parent">親となるタグカテゴリ ViewModel（表示専用の場合は null）。</param>
	/// <param name="tag">対象のタグモデル。</param>
	/// <param name="tagsManager">タグマネージャー。</param>
	/// <param name="tagModelFactory">タグモデルファクトリー。</param>
	/// <param name="onTagMoved">カテゴリ移動完了時に呼び出されるコールバック。</param>
	public TagViewModel(
		TagCategoryViewModel? parent,
		ITagModel tag,
		ITagsManager tagsManager,
		ITagModelFactory tagModelFactory,
		Action<ITagModel>? onTagMoved = null) {
		this._parentCategory = parent;
		this._tagsManager = tagsManager;
		this._onTagMoved = onTagMoved;
		this.Model = tag;

		this.TagName = new BindableReactiveProperty<string>(tag.TagName).AddTo(this.CompositeDisposable);
		this.Ruby = new BindableReactiveProperty<string>(tag.Ruby ?? string.Empty).AddTo(this.CompositeDisposable);
		this.Detail = new BindableReactiveProperty<string>(tag.Detail).AddTo(this.CompositeDisposable);
		this.TagCategory = new BindableReactiveProperty<TagCategoryViewModel?>(parent).AddTo(this.CompositeDisposable);
		this.RepresentativeText = new BindableReactiveProperty<string?>().AddTo(this.CompositeDisposable);
		this.UsageCount = tag.UsageCount.ToBindableReactiveProperty().AddTo(this.CompositeDisposable);
		this.TreeIndent = new BindableReactiveProperty<double>(0).AddTo(this.CompositeDisposable);
		this.ParentPathText = new BindableReactiveProperty<string?>().AddTo(this.CompositeDisposable);
		this.ParentTagName = new BindableReactiveProperty<string?>(this.FindParentTagName()).AddTo(this.CompositeDisposable);
		this.HasParentTag = this.ParentTagName.Select(x => x != null).ToBindableReactiveProperty(false).AddTo(this.CompositeDisposable);
		this.ClearParentTagCommand = new ReactiveCommand().AddTo(this.CompositeDisposable);
		this.TagNameValidation = new BindableReactiveProperty<TagNameValidationResult>(TagNameValidationResult.Valid).AddTo(this.CompositeDisposable);
		this.IsTagNameEmpty = this.TagNameValidation
			.Select(x => x == TagNameValidationResult.Empty)
			.ToBindableReactiveProperty(false)
			.AddTo(this.CompositeDisposable);
		this.IsTagNameDuplicate = this.TagNameValidation
			.Select(x => x == TagNameValidationResult.Duplicate)
			.ToBindableReactiveProperty(false)
			.AddTo(this.CompositeDisposable);
		this.AddTagAliasCommand = new ReactiveCommand().AddTo(this.CompositeDisposable);
		this.RemoveTagAliasCommand = new ReactiveCommand<TagAliasViewModel>().AddTo(this.CompositeDisposable);
		this._saveTrigger = new Subject<Unit>().AddTo(this.CompositeDisposable);

		this._tagAliases.AddRange(tag.TagAliases.Select(x => new TagAliasViewModel(x, this)));
		this.TagAliases = this._tagAliases.ToNotifyCollectionChanged(SynchronizationContextCollectionEventDispatcher.Current).AddTo(this.CompositeDisposable);

		// モデルからの変更通知を ViewModel へ同期
		tag.Changed?.Subscribe(_ => {
			this.SyncFromModel();
		}).AddTo(this.CompositeDisposable);

		// 親カテゴリが存在する（TagManager で編集対象となっている）場合のみ自動保存を有効化
		if (parent != null) {
			// 親タグの名前変更や親子関係の変更を表示に反映する
			tagsManager.TagChanged
				.Where(x => x.TagId == tag.ParentTagId)
				.ToUnit()
				.Merge(tagsManager.TagHierarchyChanged)
				.Subscribe(_ => this.ParentTagName.Value = this.FindParentTagName())
				.AddTo(this.CompositeDisposable);

			this.ClearParentTagCommand.SubscribeAwait(async (_, ct) => {
				await this.SetParentTagAsync(null);
			}, AwaitOperation.Drop).AddTo(this.CompositeDisposable);

			// 入力中の名前が空や重複になっていないかを、保存を待たずに表示する
			this.TagName
				.Subscribe(x => this.TagNameValidation.Value = tagsManager.ValidateTagName(x, tag))
				.AddTo(this.CompositeDisposable);

			this.TagName.Skip(1)
				.ToUnit()
				.Merge(this.Ruby.Skip(1).ToUnit())
				.Merge(this.Detail.Skip(1).ToUnit())
				.Where(_ => !this._isSyncingFromModel)
				.Subscribe(_ => this.RequestSave())
				.AddTo(this.CompositeDisposable);

			this._saveTrigger
				.ThrottleLast(TimeSpan.FromMilliseconds(300))
				.ObserveOnCurrentSynchronizationContext()
				.SubscribeAwait(async (_, ct) => {
					await this.SaveChangesAsync();
				}, AwaitOperation.Sequential)
				.AddTo(this.CompositeDisposable);

			this.TagCategory.Skip(1)
				.Where(x => x != null && !this._isSyncingFromModel)
				.SubscribeAwait(async (_, ct) => {
					await this.SaveChangesAsync();
				}, AwaitOperation.Sequential)
				.AddTo(this.CompositeDisposable);

			this.RemoveTagAliasCommand.SubscribeAwait(async (x, ct) => {
				if (this._tagAliases.Remove(x)) {
					x.Dispose();
					await this.SaveChangesAsync();
				}
			}, AwaitOperation.Sequential).AddTo(this.CompositeDisposable);

			this.AddTagAliasCommand.SubscribeAwait(async (_, ct) => {
				this._tagAliases.Add(new TagAliasViewModel(tagModelFactory.CreateAlias(), this));
				await this.SaveChangesAsync();
			}, AwaitOperation.Sequential).AddTo(this.CompositeDisposable);
		}
	}

	/// <summary>
	/// タグモデルを取得します。
	/// </summary>
	public ITagModel Model {
		get;
	}

	/// <summary>
	/// タグ名を取得します。
	/// </summary>
	public BindableReactiveProperty<string> TagName {
		get;
	}

	/// <summary>
	/// タグの読み仮名を取得します。
	/// </summary>
	public BindableReactiveProperty<string> Ruby {
		get;
	}

	/// <summary>
	/// タグの詳細説明を取得します。
	/// </summary>
	public BindableReactiveProperty<string> Detail {
		get;
	}

	/// <summary>
	/// 所属するタグカテゴリを取得します。
	/// </summary>
	public BindableReactiveProperty<TagCategoryViewModel?> TagCategory {
		get;
	}

	/// <summary>
	/// タグ別名（エイリアス）のリストを取得します。
	/// </summary>
	public INotifyCollectionChangedSynchronizedViewList<TagAliasViewModel> TagAliases {
		get;
	}

	/// <summary>
	/// タグ別名を追加するコマンドを取得します。
	/// </summary>
	public ReactiveCommand AddTagAliasCommand {
		get;
	}

	/// <summary>
	/// タグ別名を削除するコマンドを取得します。
	/// </summary>
	public ReactiveCommand<TagAliasViewModel> RemoveTagAliasCommand {
		get;
	}

	/// <summary>
	/// 検索サジェスト等で使用される代表テキストを取得します。
	/// </summary>
	public BindableReactiveProperty<string?> RepresentativeText {
		get;
	}

	/// <summary>
	/// タグの使用回数を取得します。
	/// </summary>
	public BindableReactiveProperty<int> UsageCount {
		get;
	}

	/// <summary>
	/// タグ一覧の木表示で使う字下げ幅を取得します。
	/// </summary>
	public BindableReactiveProperty<double> TreeIndent {
		get;
	}

	/// <summary>
	/// 親が一覧の外にある最上位のタグで表示する、祖先のパス（「動物 › 哺乳類」）を取得します。表示しない場合は null。
	/// </summary>
	public BindableReactiveProperty<string?> ParentPathText {
		get;
	}

	/// <summary>
	/// 親タグの名前を取得します。親がない場合は null。
	/// </summary>
	public BindableReactiveProperty<string?> ParentTagName {
		get;
	}

	/// <summary>
	/// 親タグがあるかどうかを取得します。
	/// </summary>
	public BindableReactiveProperty<bool> HasParentTag {
		get;
	}

	/// <summary>
	/// 親タグを外すコマンドを取得します。
	/// </summary>
	public ReactiveCommand ClearParentTagCommand {
		get;
	}

	/// <summary>
	/// 入力中のタグ名の検証結果を取得します。空や重複の名前は保存されず、元の名前のままになります。
	/// </summary>
	public BindableReactiveProperty<TagNameValidationResult> TagNameValidation {
		get;
	}

	/// <summary>
	/// 入力中のタグ名が空かどうかを取得します。
	/// </summary>
	public BindableReactiveProperty<bool> IsTagNameEmpty {
		get;
	}

	/// <summary>
	/// 入力中のタグ名が他のタグと重複しているかどうかを取得します。
	/// </summary>
	public BindableReactiveProperty<bool> IsTagNameDuplicate {
		get;
	}

	/// <summary>
	/// テキスト等の変更に対するデバウンス保存を要求します。
	/// </summary>
	public void RequestSave() {
		if (this._isSyncingFromModel) {
			return;
		}
		this._hasUnsavedChanges = true;
		this._saveTrigger.OnNext(Unit.Default);
	}

	/// <summary>
	/// タグ一覧の木表示での位置（深さと、最上位のときに表示する祖先のパス）を更新します。
	/// </summary>
	/// <param name="depth">木の深さ（最上位は 0）</param>
	/// <param name="parentPathText">祖先のパス。表示しない場合は null</param>
	public void UpdateTreePosition(int depth, string? parentPathText) {
		this.TreeIndent.Value = depth * TagCategoryViewModel.TreeIndentWidth;
		this.ParentPathText.Value = parentPathText;
	}

	/// <summary>
	/// <paramref name="child"/> をこのタグの子にできるかを取得します。自分自身や自分の祖先は子にできません。
	/// </summary>
	/// <param name="child">子にするタグ</param>
	/// <returns>子にできる場合は true</returns>
	public bool CanAcceptChild(TagViewModel child) {
		ArgumentNullException.ThrowIfNull(child);
		return child.Model.ParentTagId != this.Model.TagId && this._tagsManager.CanSetParentTag(child.Model, this.Model);
	}

	/// <summary>
	/// 親タグの候補として、入力した文字に一致し、親にしても循環しないタグを取得します。
	/// </summary>
	/// <param name="text">絞り込み文字列</param>
	/// <param name="maxCount">最大件数</param>
	/// <returns>候補のタグ</returns>
	public IReadOnlyList<ParentTagCandidate> GetParentTagCandidates(string? text, int maxCount = 20) {
		var filter = text?.Trim() ?? string.Empty;
		return [.. this._tagsManager.Tags
			.Where(x => x != this.Model && x.TagId != this.Model.ParentTagId)
			.Where(x => filter.Length == 0 || x.MatchesFilter(filter, out _))
			.Where(x => this._tagsManager.CanSetParentTag(this.Model, x))
			.OrderByDescending(x => x.UsageCount.Value)
			.Take(maxCount)
			.Select(x => new ParentTagCandidate(x, string.Join(" › ", this._tagsManager.GetAncestorTags(x).Reverse().Select(a => a.TagName))))];
	}

	/// <summary>
	/// 親タグを変更します。親にすると循環するタグは設定しません。
	/// </summary>
	/// <param name="parent">新しい親タグ。親を外す場合は null</param>
	/// <returns>変更した場合は true</returns>
	public async Task<bool> SetParentTagAsync(ITagModel? parent) {
		var changed = await this._tagsManager.SetParentTagAsync(this.Model, parent);
		this.ParentTagName.Value = this.FindParentTagName();
		return changed;
	}

	private string? FindParentTagName() {
		var parentId = this.Model.ParentTagId;
		return parentId == null ? null : this._tagsManager.Tags.FirstOrDefault(x => x.TagId == parentId)?.TagName;
	}

	/// <inheritdoc/>
	public void NotifyTagAliasChanged() {
		this.RequestSave();
	}

	private void SyncFromModel() {
		this._isSyncingFromModel = true;
		try {
			// 保存時に前後の空白を除くため、入力途中の空白を消さないよう前後の空白を除いて比較する。
			// また、空や重複で保存されなかった入力は、元の名前で上書きせずに残して検証結果を表示し続ける
			if (this.TagNameValidation.Value == TagNameValidationResult.Valid && this.TagName.Value.Trim() != this.Model.TagName) {
				this.TagName.Value = this.Model.TagName;
			}
			var ruby = this.Model.Ruby ?? string.Empty;
			if (this.Ruby.Value != ruby) {
				this.Ruby.Value = ruby;
			}
			if (this.Detail.Value != this.Model.Detail) {
				this.Detail.Value = this.Model.Detail;
			}
		} finally {
			this._isSyncingFromModel = false;
		}
	}

	private async Task SaveChangesAsync() {
		if (!this._tagsManager.Tags.Contains(this.Model)) {
			this._hasUnsavedChanges = false;
			return;
		}

		var targetCategoryVm = this.TagCategory.Value ?? this._parentCategory;
		if (targetCategoryVm == null) {
			this._hasUnsavedChanges = false;
			return;
		}

		var targetCategoryModel = targetCategoryVm.Model;
		var categoryMoved = this._parentCategory != null && targetCategoryModel != this._parentCategory.Model;
		var tagName = this.TagName.Value;
		var ruby = string.IsNullOrEmpty(this.Ruby.Value) ? null : this.Ruby.Value;
		var detail = this.Detail.Value;
		var aliases = this._tagAliases.Select(x => x.Model).ToArray();

		this._hasUnsavedChanges = false;
		await this._tagsManager.UpdateTagAsync(this.Model, targetCategoryModel, tagName, ruby, detail, aliases);

		if (categoryMoved) {
			this._onTagMoved?.Invoke(this.Model);
		}
	}

	/// <summary>
	/// 待機しない非同期処理の失敗を、R3 の未処理例外ハンドラーへ渡します。
	/// </summary>
	/// <param name="task">監視する処理</param>
	private static void ObserveFailure(Task task) {
		_ = task.ContinueWith(
			t => ObservableSystem.GetUnhandledExceptionHandler()(t.Exception!.GetBaseException()),
			CancellationToken.None,
			TaskContinuationOptions.OnlyOnFaulted | TaskContinuationOptions.ExecuteSynchronously,
			TaskScheduler.Default);
	}

	/// <inheritdoc/>
	protected override void Dispose(bool disposing) {
		if (disposing) {
			if (this._hasUnsavedChanges && this._tagsManager.Tags.Contains(this.Model)) {
				var targetCategoryModel = (this.TagCategory.Value ?? this._parentCategory)?.Model;
				if (targetCategoryModel != null) {
					this._hasUnsavedChanges = false;
					var tagName = this.TagName.Value;
					var ruby = string.IsNullOrEmpty(this.Ruby.Value) ? null : this.Ruby.Value;
					var detail = this.Detail.Value;
					var aliases = this._tagAliases.Select(x => x.Model).ToArray();
					// Dispose は待機できないため保存の完了は待たないが、失敗を握りつぶさないよう
					// R3 の未処理例外ハンドラー（ログ出力と画面への通知）へ渡す
					ObserveFailure(this._tagsManager.UpdateTagAsync(this.Model, targetCategoryModel, tagName, ruby, detail, aliases));
				}
			}

			foreach (var alias in this._tagAliases) {
				alias.Dispose();
			}
			this._tagAliases.Clear();
		}
		base.Dispose(disposing);
	}
}