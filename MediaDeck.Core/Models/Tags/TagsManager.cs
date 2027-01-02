using System.Collections.Concurrent;
using MediaDeck.Common.Base;
using MediaDeck.Common.Utilities;
using MediaDeck.Composition.Database;
using MediaDeck.Composition.Interfaces.Files;
using MediaDeck.Composition.Interfaces.MediaItemTypes.Models;
using MediaDeck.Composition.Interfaces.Tags;
using MediaDeck.Composition.Stores.Config.Model;
using MediaDeck.Composition.Tables;
using MediaDeck.Core.Models.Files.Filter.FilterItemObjects;
using MediaDeck.Core.Models.Files.SearchConditions;

namespace MediaDeck.Core.Models.Tags;

/// <summary>
/// タグおよびタグカテゴリーの永続化とインメモリ状態を管理するマネージャークラス。
/// </summary>
[Inject(InjectServiceLifetime.Singleton, typeof(ITagsManager))]
public class TagsManager : ModelBase, ITagsManager {
	private readonly IDbContextFactory<MediaDeckDbContext> _dbFactory;
	private readonly ITagModelFactory _tagModelFactory;
	private readonly IDatabaseWriteCoordinator _databaseWriteCoordinator;
	private readonly SearchDefinitionsConfigModel? _searchDefinitions;
	private readonly ISearchConditionSerializer? _searchConditionSerializer;
	private readonly Subject<ITagModel> _tagChanged;
	private readonly Subject<TagMergedEvent> _tagMerged;
	private readonly Subject<ITagCategoryModel> _tagCategoryChanged;
	private readonly Subject<Unit> _tagHierarchyChanged;
	private readonly Subject<Unit> _usageCountChanged;
	private bool _isInitialized;

	private readonly ObservableList<ITagCategoryModel> _tagCategories = [];
	private readonly ObservableList<ITagModel> _tags = [];

	/// <summary>
	/// <see cref="_tags"/> を ID で引くための辞書。一覧の読み込みではファイルごとにバックグラウンドのスレッドから引くため、全件を探さずに済むようにする。
	/// <see cref="_tags"/> の変更通知を受けた側が引いても食い違わないよう、必ず <see cref="_tags"/> より先に更新する。
	/// </summary>
	private readonly ConcurrentDictionary<int, ITagModel> _tagsById = new();

	/// <summary>
	/// <see cref="TagsManager"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="dbFactory">DBコンテキストファクトリ</param>
	/// <param name="tagModelFactory">タグモデルファクトリ</param>
	/// <param name="databaseWriteCoordinator">データベース書き込み直列化サービス</param>
	/// <param name="searchDefinitions">保存されているフィルター条件。条件の中のタグの名前を、今のタグに合わせるために使う</param>
	/// <param name="searchConditionSerializer">スマートアルバムの検索条件の変換。条件の中のタグを、統合先のタグに付け替えるために使う</param>
	public TagsManager(
		IDbContextFactory<MediaDeckDbContext> dbFactory,
		ITagModelFactory tagModelFactory,
		IDatabaseWriteCoordinator databaseWriteCoordinator,
		SearchDefinitionsConfigModel? searchDefinitions = null,
		ISearchConditionSerializer? searchConditionSerializer = null) {
		this._dbFactory = dbFactory;
		this._tagModelFactory = tagModelFactory;
		this._databaseWriteCoordinator = databaseWriteCoordinator;
		this._searchDefinitions = searchDefinitions;
		this._searchConditionSerializer = searchConditionSerializer;
		this._tagChanged = new Subject<ITagModel>().AddTo(this.CompositeDisposable);
		this._tagMerged = new Subject<TagMergedEvent>().AddTo(this.CompositeDisposable);
		this._tagCategoryChanged = new Subject<ITagCategoryModel>().AddTo(this.CompositeDisposable);
		this._tagHierarchyChanged = new Subject<Unit>().AddTo(this.CompositeDisposable);
		this._usageCountChanged = new Subject<Unit>().AddTo(this.CompositeDisposable);
	}

	/// <inheritdoc />
	public IReadOnlyObservableList<ITagCategoryModel> TagCategories {
		get {
			return this._tagCategories;
		}
	}

	/// <inheritdoc />
	public IReadOnlyObservableList<ITagModel> Tags {
		get {
			return this._tags;
		}
	}

	/// <inheritdoc />
	public Observable<Unit> UsageCountChanged {
		get {
			return this._usageCountChanged.AsObservable();
		}
	}

	/// <inheritdoc />
	public Observable<ITagModel> TagChanged {
		get {
			return this._tagChanged.AsObservable();
		}
	}

	/// <inheritdoc />
	public Observable<ITagCategoryModel> TagCategoryChanged {
		get {
			return this._tagCategoryChanged.AsObservable();
		}
	}

	/// <inheritdoc />
	public Observable<Unit> TagHierarchyChanged {
		get {
			return this._tagHierarchyChanged.AsObservable();
		}
	}

	/// <inheritdoc />
	public Observable<TagMergedEvent> TagMerged {
		get {
			return this._tagMerged.AsObservable();
		}
	}

	/// <inheritdoc />
	public IReadOnlyList<int> GetSelfAndDescendantTagIds(int tagId) {
		return TagHierarchy.GetSelfAndDescendantIds(this._tags.Select(x => (x.TagId, x.ParentTagId)), tagId);
	}

	/// <inheritdoc />
	public IReadOnlyList<ITagModel> GetAncestorTags(ITagModel tagModel) {
		ArgumentNullException.ThrowIfNull(tagModel);
		return [.. TagHierarchy.GetAncestorIds(id => this.FindTagById(id)?.ParentTagId, tagModel.TagId)
			.Select(this.FindTagById)
			.OfType<ITagModel>()];
	}

	/// <inheritdoc />
	public bool CanSetParentTag(ITagModel tagModel, ITagModel? parent) {
		ArgumentNullException.ThrowIfNull(tagModel);
		if (parent != null && !this._tags.Contains(parent)) {
			return false;
		}
		return TagHierarchy.CanSetParent(id => this.FindTagById(id)?.ParentTagId, tagModel.TagId, parent?.TagId);
	}

	/// <inheritdoc />
	public async Task<bool> SetParentTagAsync(ITagModel tagModel, ITagModel? parent) {
		ArgumentNullException.ThrowIfNull(tagModel);
		if (!this._tags.Contains(tagModel) || !this.CanSetParentTag(tagModel, parent)) {
			return false;
		}
		var parentId = parent?.TagId;
		if (tagModel.ParentTagId == parentId) {
			return true;
		}

		var tagId = tagModel.TagId;
		await this._databaseWriteCoordinator.ExecuteAsync(async ct => {
			await using var db = await this._dbFactory.CreateDbContextAsync(ct);
			await db.Tags
				.Where(x => x.TagId == tagId)
				.ExecuteUpdateAsync(x => x.SetProperty(t => t.ParentTagId, parentId), ct);
		});

		tagModel.ParentTagId = parentId;
		tagModel.NotifyChanged();
		this._tagChanged.OnNext(tagModel);
		this._tagHierarchyChanged.OnNext(Unit.Default);
		return true;
	}

	/// <inheritdoc />
	public ITagCategoryModel NoCategory {
		get;
		private set;
	} = null!;

	/// <inheritdoc />
	public ITagModel? FindTagById(int tagId) {
		return this._tagsById.GetValueOrDefault(tagId);
	}

	/// <inheritdoc />
	public async Task<ITagModel?> FindTagByNameAsync(string tagName) {
		var normalizedName = NormalizeTagName(tagName);
		var tag = this._tags.FirstOrDefault(x => IsSameTagName(x.TagName, normalizedName));
		return await Task.FromResult(tag);
	}

	/// <inheritdoc />
	public TagNameValidationResult ValidateTagName(string? tagName, ITagModel? self = null) {
		var normalizedName = NormalizeTagName(tagName);
		if (normalizedName.Length == 0) {
			return TagNameValidationResult.Empty;
		}

		var duplicated = this._tags.Any(x => !ReferenceEquals(x, self) && IsSameTagName(x.TagName, normalizedName));
		return duplicated ? TagNameValidationResult.Duplicate : TagNameValidationResult.Valid;
	}

	/// <inheritdoc />
	public string CreateUniqueTagName(string baseName) {
		var normalizedName = NormalizeTagName(baseName);
		var usedNames = this._tags.Select(x => x.TagName).ToHashSet(SqliteNoCaseComparer.Instance);
		if (normalizedName.Length > 0 && !usedNames.Contains(normalizedName)) {
			return normalizedName;
		}

		for (var number = 2; ; number++) {
			var candidate = normalizedName.Length > 0 ? $"{normalizedName} ({number})" : $"({number})";
			if (!usedNames.Contains(candidate)) {
				return candidate;
			}
		}
	}

	/// <summary>
	/// 比較と保存に使うため、タグ名の前後の空白を取り除きます。
	/// </summary>
	/// <param name="tagName">タグ名</param>
	/// <returns>前後の空白を除いたタグ名</returns>
	private static string NormalizeTagName(string? tagName) {
		return tagName?.Trim() ?? string.Empty;
	}

	/// <summary>
	/// 同じタグ名とみなすかどうかを、DB の一意制約と同じ規則（英字の大文字と小文字を区別しない）で判定します。
	/// </summary>
	/// <param name="left">タグ名</param>
	/// <param name="right">比較するタグ名</param>
	/// <returns>同じタグ名とみなす場合は <c>true</c></returns>
	private static bool IsSameTagName(string left, string right) {
		return SqliteNoCaseComparer.Instance.Equals(left, right);
	}

	/// <inheritdoc />
	public async Task<ITagCategoryModel> CreateTagCategoryAsync(string name = "", string detail = "") {
		var entity = new TagCategory {
			TagCategoryName = name,
			Detail = detail,
			Tags = []
		};
		await this._databaseWriteCoordinator.ExecuteAsync(async ct => {
			await using var db = await this._dbFactory.CreateDbContextAsync(ct);
			await db.TagCategories.AddAsync(entity, ct);
			await db.SaveChangesAsync(ct);
		});

		var model = this._tagModelFactory.CreateCategory(entity);
		this._tagCategories.Add(model);
		return model;
	}

	/// <inheritdoc />
	public async Task UpdateTagCategoryAsync(ITagCategoryModel categoryModel, string name, string detail) {
		if (categoryModel == this.NoCategory || categoryModel.TagCategoryId == null) {
			return;
		}

		var categoryId = categoryModel.TagCategoryId;
		await this._databaseWriteCoordinator.ExecuteAsync(async ct => {
			await using var db = await this._dbFactory.CreateDbContextAsync(ct);
			var entity = await db.TagCategories.FirstOrDefaultAsync(x => x.TagCategoryId == categoryId, ct);
			if (entity != null) {
				entity.TagCategoryName = name;
				entity.Detail = detail;
				await db.SaveChangesAsync(ct);
			}
		});

		categoryModel.TagCategoryName = name;
		categoryModel.Detail = detail;
		categoryModel.NotifyChanged();
		this._tagCategoryChanged.OnNext(categoryModel);
	}

	/// <inheritdoc />
	public async Task DeleteTagCategoryAsync(ITagCategoryModel categoryModel) {
		if (categoryModel == this.NoCategory) {
			return;
		}

		if (categoryModel.TagCategoryId != null) {
			var categoryId = categoryModel.TagCategoryId.Value;
			await this._databaseWriteCoordinator.ExecuteAsync(async ct => {
				await using var db = await this._dbFactory.CreateDbContextAsync(ct);
				await using var transaction = await db.Database.BeginTransactionAsync(ct);

				var tagsInCategory = await db.Tags.Where(x => x.TagCategoryId == categoryId).ToArrayAsync(ct);
				foreach (var tagEntity in tagsInCategory) {
					tagEntity.TagCategoryId = null;
				}

				var entity = await db.TagCategories.FirstOrDefaultAsync(x => x.TagCategoryId == categoryId, ct);
				if (entity != null) {
					db.TagCategories.Remove(entity);
				}

				await db.SaveChangesAsync(ct);
				await transaction.CommitAsync(ct);
			});
		}

		this._tagCategories.Remove(categoryModel);

		var targetTags = categoryModel.Tags.ToArray();
		foreach (var targetTag in targetTags) {
			targetTag.TagCategoryId = null;
			targetTag.TagCategory = this.NoCategory;
			this.NoCategory.AddTag(targetTag);
			targetTag.NotifyChanged();
			this._tagChanged.OnNext(targetTag);
		}
		categoryModel.ClearTags();
		categoryModel.Dispose();
	}

	/// <inheritdoc />
	public async Task<ITagModel?> CreateTagImmediatelyAsync(int? tagCategoryId, string tagName, string? ruby, string detail, IEnumerable<ITagAliasModel> aliases) {
		ArgumentNullException.ThrowIfNull(aliases);
		var normalizedName = NormalizeTagName(tagName);
		if (normalizedName.Length == 0) {
			return null;
		}

		// 同じ名前のタグは作らず、既存のタグを使う（DB にも一意制約がある）
		var existingTag = this._tags.FirstOrDefault(x => IsSameTagName(x.TagName, normalizedName));
		if (existingTag != null) {
			return existingTag;
		}

		var tag = new Tag {
			TagCategoryId = tagCategoryId,
			TagName = normalizedName,
			Ruby = string.IsNullOrEmpty(ruby) ? null : ruby,
			Detail = detail,
			TagAliases = [],
			MediaItemTags = [],
			TagCategory = null
		};
		var aliasSources = aliases.ToArray();
		await this._databaseWriteCoordinator.ExecuteAsync(async ct => {
			await using var db = await this._dbFactory.CreateDbContextAsync(ct);
			await using var transaction = await db.Database.BeginTransactionAsync(ct);
			await db.AddAsync(tag, ct);
			await db.SaveChangesAsync(ct);
			await db.Entry(tag).Reference(x => x.TagCategory).LoadAsync(ct);

			var aliasList = aliasSources.Select((x, i) => new TagAlias {
				TagId = tag.TagId,
				TagAliasId = i,
				Alias = x.Alias,
				Ruby = string.IsNullOrEmpty(x.Ruby) ? null : x.Ruby
			}).ToArray();

			if (aliasList.Length > 0) {
				await db.TagAliases.AddRangeAsync(aliasList, ct);
				await db.SaveChangesAsync(ct);
			}

			await transaction.CommitAsync(ct);
		});

		var categoryModel = this._tagCategories.FirstOrDefault(x => x.TagCategoryId == tagCategoryId)
			?? this._tagCategories.First(x => x.TagCategoryId == null);
		var newTagModel = this._tagModelFactory.Create(tag, categoryModel);
		categoryModel.AddTag(newTagModel);
		this._tagsById[newTagModel.TagId] = newTagModel;
		this._tags.Add(newTagModel);
		this.SyncSavedFilters();
		return newTagModel;
	}

	/// <inheritdoc />
	public async Task<TagNameValidationResult> UpdateTagAsync(ITagModel tagModel, ITagCategoryModel targetCategory, string tagName, string? ruby, string detail, IEnumerable<ITagAliasModel> aliases) {
		// 空や重複した名前は保存せず、元の名前のまま他の項目だけを保存する
		var nameValidation = this.ValidateTagName(tagName, tagModel);
		var resolvedName = nameValidation == TagNameValidationResult.Valid ? NormalizeTagName(tagName) : tagModel.TagName;
		var resolvedCategory = this._tagCategories.Contains(targetCategory) ? targetCategory : this.NoCategory;
		var targetCategoryId = resolvedCategory.TagCategoryId;
		var normalizedRuby = string.IsNullOrEmpty(ruby) ? null : ruby;
		var aliasEntities = aliases.Select((x, i) => new TagAlias {
			TagId = tagModel.TagId,
			TagAliasId = i,
			Alias = x.Alias,
			Ruby = string.IsNullOrEmpty(x.Ruby) ? null : x.Ruby
		}).ToArray();

		var tagId = tagModel.TagId;
		await this._databaseWriteCoordinator.ExecuteAsync(async ct => {
			await using var db = await this._dbFactory.CreateDbContextAsync(ct);
			await using var transaction = await db.Database.BeginTransactionAsync(ct);
			var tagEntity = await db.Tags.Include(x => x.TagAliases).FirstOrDefaultAsync(x => x.TagId == tagId, ct);
			if (tagEntity != null) {
				tagEntity.TagCategoryId = targetCategoryId;
				tagEntity.TagName = resolvedName;
				tagEntity.Ruby = normalizedRuby;
				tagEntity.Detail = detail;

				db.TagAliases.RemoveRange(tagEntity.TagAliases);
				if (aliasEntities.Length > 0) {
					await db.TagAliases.AddRangeAsync(aliasEntities, ct);
				}

				await db.SaveChangesAsync(ct);
			}
			await transaction.CommitAsync(ct);
		});

		tagModel.TagName = resolvedName;
		tagModel.Ruby = normalizedRuby;
		tagModel.Detail = detail;
		tagModel.TagCategoryId = targetCategoryId;
		tagModel.TagAliases = [.. aliasEntities.Select(this._tagModelFactory.CreateAlias)];

		if (tagModel.TagCategory != resolvedCategory) {
			tagModel.TagCategory.RemoveTag(tagModel);
			resolvedCategory.AddTag(tagModel);
			tagModel.TagCategory = resolvedCategory;
		}

		tagModel.NotifyChanged();
		this._tagChanged.OnNext(tagModel);
		this.SyncSavedFilters();
		return nameValidation;
	}

	/// <inheritdoc />
	public async Task DeleteTagAsync(ITagModel tagModel) {
		var tagId = tagModel.TagId;
		var parentId = tagModel.ParentTagId;
		await this._databaseWriteCoordinator.ExecuteAsync(async ct => {
			await using var db = await this._dbFactory.CreateDbContextAsync(ct);
			await using var transaction = await db.Database.BeginTransactionAsync(ct);
			// 子タグは階層が途切れないよう、削除するタグの親へ付け替える
			await db.Tags
				.Where(x => x.ParentTagId == tagId)
				.ExecuteUpdateAsync(x => x.SetProperty(t => t.ParentTagId, parentId), ct);
			var entities = await db.Tags.Where(x => x.TagId == tagId).ToArrayAsync(ct);
			if (entities.Length > 0) {
				db.Tags.RemoveRange(entities);
				await db.SaveChangesAsync(ct);
			}
			await transaction.CommitAsync(ct);
		});

		var children = this._tags.Where(x => x.ParentTagId == tagId).ToArray();
		foreach (var child in children) {
			child.ParentTagId = parentId;
			child.NotifyChanged();
			this._tagChanged.OnNext(child);
		}

		this.RemoveTagModel(tagModel);
		if (children.Length > 0) {
			this._tagHierarchyChanged.OnNext(Unit.Default);
		}
	}

	/// <summary>
	/// データベースから削除したタグを、メモリ上の一覧から取り除きます。
	/// </summary>
	/// <param name="tagModel">削除したタグ</param>
	private void RemoveTagModel(ITagModel tagModel) {
		this._tagsById.TryRemove(tagModel.TagId, out _);
		this._tags.Remove(tagModel);
		foreach (var categoryModel in this._tagCategories) {
			categoryModel.RemoveTag(tagModel);
		}
		tagModel.Dispose();
	}

	/// <inheritdoc />
	public async Task<TagMergePreview?> CreateMergePreviewAsync(ITagModel source, ITagModel target, CancellationToken cancellationToken = default) {
		if (!this.CanMergeTag(source, target)) {
			return null;
		}
		var plan = TagMergePlanner.Create(source, target, this._tags);
		var sourceId = source.TagId;
		var targetId = target.TagId;
		await using var db = await this._dbFactory.CreateDbContextAsync(cancellationToken);
		var sourceFileCount = await db.MediaItemTags.CountAsync(x => x.TagId == sourceId, cancellationToken);
		var targetFileCount = await db.MediaItemTags.CountAsync(x => x.TagId == targetId, cancellationToken);
		var sharedFileCount = await db.MediaItemTags.CountAsync(
			x => x.TagId == sourceId && db.MediaItemTags.Any(t => t.MediaItemId == x.MediaItemId && t.TagId == targetId),
			cancellationToken);
		return new TagMergePreview(plan, sourceFileCount, targetFileCount, sharedFileCount);
	}

	/// <inheritdoc />
	public async Task<bool> MergeTagAsync(ITagModel source, ITagModel target) {
		if (!this.CanMergeTag(source, target)) {
			return false;
		}
		var plan = TagMergePlanner.Create(source, target, this._tags);
		var aliasEntities = plan.Aliases.Select((x, i) => new TagAlias {
			TagId = target.TagId,
			TagAliasId = i,
			Alias = x.Alias,
			Ruby = x.Ruby
		}).ToArray();
		var movedFileCount = await this._databaseWriteCoordinator.ExecuteAsync(ct => this.MergeTagInDatabaseAsync(plan, aliasEntities, ct));

		// メモリ上のモデルは DB への反映が確定してから更新する
		target.TagAliases = [.. aliasEntities.Select(this._tagModelFactory.CreateAlias)];
		target.UsageCount.Value += movedFileCount;
		foreach (var child in plan.AddedChildren) {
			child.ParentTagId = target.TagId;
		}
		plan.ReparentedChild?.ParentTagId = source.ParentTagId;

		// 検索条件などが、消えるタグを削除されたものとして扱う前に、統合先のタグに付け替える
		source.MergedInto = target;
		this._tagMerged.OnNext(new TagMergedEvent(source, target));
		if (this._searchDefinitions is { } searchDefinitions) {
			TagFilterItemObject.ReplaceMergedTag(searchDefinitions.FilteringConditions, source.TagId, target);
		}

		this.RemoveTagModel(source);
		foreach (var changedTag in plan.AddedChildren.Append(plan.ReparentedChild).Append(target).OfType<ITagModel>().Distinct()) {
			changedTag.NotifyChanged();
			this._tagChanged.OnNext(changedTag);
		}
		if (plan.AddedChildren.Count > 0 || plan.ReparentedChild != null) {
			this._tagHierarchyChanged.OnNext(Unit.Default);
		}
		this._usageCountChanged.OnNext(Unit.Default);
		return true;
	}

	/// <summary>
	/// <paramref name="source"/> を <paramref name="target"/> に統合できるかどうかを取得します。
	/// </summary>
	/// <param name="source">統合されて消えるタグ</param>
	/// <param name="target">統合先のタグ</param>
	/// <returns>別々のタグで、どちらも今ある場合は <c>true</c></returns>
	private bool CanMergeTag(ITagModel source, ITagModel target) {
		ArgumentNullException.ThrowIfNull(source);
		ArgumentNullException.ThrowIfNull(target);
		return source.TagId != target.TagId && this._tags.Contains(source) && this._tags.Contains(target);
	}

	/// <summary>
	/// タグの統合をデータベースに反映します。途中で失敗した場合は、すべて元のままにします。
	/// </summary>
	/// <param name="plan">統合の内容</param>
	/// <param name="aliases">統合後の統合先のエイリアス</param>
	/// <param name="ct">キャンセルトークン</param>
	/// <returns>新しく統合先のタグが付いたファイルの数</returns>
	private async Task<int> MergeTagInDatabaseAsync(TagMergePlan plan, TagAlias[] aliases, CancellationToken ct) {
		var sourceId = plan.Source.TagId;
		var targetId = plan.Target.TagId;
		await using var db = await this._dbFactory.CreateDbContextAsync(ct);
		await using var transaction = await db.Database.BeginTransactionAsync(ct);

		// 両方のタグが付いているファイルは付け替えない。残った元のタグの行は、タグと一緒に消える
		var movedFileCount = await db.MediaItemTags
			.Where(x => x.TagId == sourceId && !db.MediaItemTags.Any(t => t.MediaItemId == x.MediaItemId && t.TagId == targetId))
			.ExecuteUpdateAsync(x => x.SetProperty(t => t.TagId, targetId), ct);

		if (plan.ReparentedChild is { TagId: var reparentedChildId }) {
			var sourceParentId = plan.Source.ParentTagId;
			await db.Tags
				.Where(x => x.TagId == reparentedChildId)
				.ExecuteUpdateAsync(x => x.SetProperty(t => t.ParentTagId, sourceParentId), ct);
		}
		await db.Tags
			.Where(x => x.ParentTagId == sourceId)
			.ExecuteUpdateAsync(x => x.SetProperty(t => t.ParentTagId, targetId), ct);

		db.TagAliases.RemoveRange(await db.TagAliases.Where(x => x.TagId == targetId).ToArrayAsync(ct));
		db.TagAliases.AddRange(aliases);
		await this.ReplaceMergedTagInSmartAlbumsAsync(db, sourceId, targetId, ct);
		db.Tags.RemoveRange(await db.Tags.Where(x => x.TagId == sourceId).ToArrayAsync(ct));
		await db.SaveChangesAsync(ct);

		await transaction.CommitAsync(ct);
		return movedFileCount;
	}

	/// <summary>
	/// スマートアルバムに保存した検索条件の、統合されて消えるタグを、統合先のタグに付け替えます。保存は呼び出し元で行います。
	/// </summary>
	/// <param name="db">DB コンテキスト</param>
	/// <param name="sourceTagId">統合されて消えるタグの ID</param>
	/// <param name="targetTagId">統合先のタグの ID</param>
	/// <param name="ct">キャンセルトークン</param>
	private async Task ReplaceMergedTagInSmartAlbumsAsync(MediaDeckDbContext db, int sourceTagId, int targetTagId, CancellationToken ct) {
		if (this._searchConditionSerializer is not { } serializer) {
			return;
		}
		foreach (var album in await db.Albums.Where(x => x.SmartSearchConditionJson != null).ToArrayAsync(ct)) {
			var conditions = serializer.Deserialize(album.SmartSearchConditionJson!).ToList();
			// 読めなかった条件や関係のない条件は、保存されている内容のまま残す
			if (TagSearchCondition.ReplaceMergedTag(conditions, sourceTagId, targetTagId)) {
				album.SmartSearchConditionJson = serializer.Serialize(conditions);
			}
		}
	}

	/// <inheritdoc />
	public async Task AddTagAsync(IMediaItemModel[] fileModels, ITagModel tag) {
		if (tag == null) {
			return;
		}

		var target = fileModels.Where(x => !x.Tags.Any(t => t.TagId == tag.TagId)).ToArray();
		if (target.Length == 0) {
			return;
		}

		var tagId = tag.TagId;
		var ids = target.Select(x => x.Id).Distinct().ToArray();
		var (registeredIds, addedCount) = await this._databaseWriteCoordinator.ExecuteAsync(async ct => {
			await using var db = await this._dbFactory.CreateDbContextAsync(ct);
			await using var transaction = await db.Database.BeginTransactionAsync(ct);
			// 別のタブなどでの変更がモデルに反映されていないことがあるため、
			// 登録が残っていて、まだタグが付いていないファイルにだけ追加する
			var isTaggedById = new Dictionary<long, bool>();
			foreach (var chunk in ids.Chunk(DatabaseQueryLimits.IdChunkSize)) {
				var states = await db.MediaItems
					.Where(x => chunk.Contains(x.MediaItemId))
					.Select(x => new { x.MediaItemId, IsTagged = x.MediaItemTags.Any(t => t.TagId == tagId) })
					.ToArrayAsync(ct);
				foreach (var state in states) {
					isTaggedById.Add(state.MediaItemId, state.IsTagged);
				}
			}
			var relations = isTaggedById.Where(x => !x.Value).Select(x => new MediaItemTag { MediaItemId = x.Key, TagId = tagId }).ToArray();
			await db.MediaItemTags.AddRangeAsync(relations, ct);
			await db.SaveChangesAsync(ct);
			await transaction.CommitAsync(ct);
			return (isTaggedById.Keys.ToHashSet(), relations.Length);
		});

		// メモリ上のモデルは DB への反映が確定してから更新する
		foreach (var file in target.Where(x => registeredIds.Contains(x.Id))) {
			file.Tags.Add(tag);
		}
		tag.UsageCount.Value += addedCount;
		this._usageCountChanged.OnNext(Unit.Default);
	}

	/// <inheritdoc />
	public async Task<IReadOnlyDictionary<long, IReadOnlyList<ITagModel>>> ImportTagsAsync(IReadOnlyCollection<TagImportItem> items) {
		ArgumentNullException.ThrowIfNull(items);
		if (items.Count == 0) {
			return new Dictionary<long, IReadOnlyList<ITagModel>>();
		}

		// SQLite の非同期メソッドは呼び出したスレッドで最後まで実行されるため、UI スレッドを止めないよう別スレッドで保存する
		var saved = await Task.Run(() => this._databaseWriteCoordinator.ExecuteAsync(async ct => {
			await using var db = await this._dbFactory.CreateDbContextAsync(ct);
			return await TagImportWriter.SaveAsync(db, items, ct);
		}));

		// メモリ上のモデルは DB への反映が確定してから更新する
		var createdModels = new Dictionary<TagImportItem, ITagModel>();
		foreach (var (item, entity) in saved.CreatedTags) {
			var model = this._tagModelFactory.Create(entity, this.NoCategory);
			createdModels.Add(item, model);
			this.NoCategory.AddTag(model);
			this._tagsById[model.TagId] = model;
			this._tags.Add(model);
		}
		var tagsByItemId = new Dictionary<long, List<ITagModel>>();
		foreach (var (item, mediaItemIds) in saved.TaggedItemIds) {
			var tag = item.ExistingTag ?? createdModels[item];
			tag.UsageCount.Value += mediaItemIds.Count;
			foreach (var mediaItemId in mediaItemIds) {
				if (!tagsByItemId.TryGetValue(mediaItemId, out var tags)) {
					tags = [];
					tagsByItemId.Add(mediaItemId, tags);
				}
				tags.Add(tag);
			}
		}
		if (createdModels.Count > 0) {
			this.SyncSavedFilters();
			this._tagHierarchyChanged.OnNext(Unit.Default);
		}
		this._usageCountChanged.OnNext(Unit.Default);
		return tagsByItemId.ToDictionary(x => x.Key, x => (IReadOnlyList<ITagModel>)x.Value);
	}

	/// <inheritdoc />
	public async Task RemoveTagAsync(IMediaItemModel[] fileModels, int tagId) {
		var target = fileModels.Where(x => x.Tags.Any(t => t.TagId == tagId)).ToArray();
		if (target.Length == 0) {
			return;
		}

		var ids = target.Select(x => x.Id).ToArray();
		var removedCount = await this._databaseWriteCoordinator.ExecuteAsync(async ct => {
			await using var db = await this._dbFactory.CreateDbContextAsync(ct);
			await using var transaction = await db.Database.BeginTransactionAsync(ct);
			var removed = 0;
			foreach (var chunk in ids.Chunk(DatabaseQueryLimits.IdChunkSize)) {
				removed += await db.MediaItemTags
					.Where(x => chunk.Contains(x.MediaItemId) && x.TagId == tagId)
					.ExecuteDeleteAsync(ct);
			}
			await transaction.CommitAsync(ct);
			return removed;
		});

		// メモリ上のモデルは DB への反映が確定してから更新する。
		// 別のタブなどですでに外されていたファイルも、表示に残らないようモデルから取り除く
		foreach (var file in target) {
			file.Tags.RemoveAll(x => x.TagId == tagId);
		}
		this.SubtractUsageCounts(new Dictionary<int, int> { [tagId] = removedCount });
	}

	/// <inheritdoc />
	public void SubtractUsageCounts(IReadOnlyDictionary<int, int> removedCounts) {
		foreach (var (tagId, count) in removedCounts) {
			var tag = this.FindTagById(tagId);
			tag?.UsageCount.Value -= count;
		}
		this._usageCountChanged.OnNext(Unit.Default);
	}

	/// <inheritdoc />
	public async Task InitializeAsync() {
		if (this._isInitialized) {
			return;
		}
		this._isInitialized = true;

		await using var db = await this._dbFactory.CreateDbContextAsync();
		var tagCategories = await db.TagCategories
			.AsNoTracking()
			.OrderBy(x => x.TagCategoryId)
			.ToArrayAsync();

		var allTags = await db.Tags
			.AsNoTracking()
			.Include(x => x.TagAliases)
			.ToArrayAsync();

		var tagUsageCounts = await db.MediaItemTags
			.AsNoTracking()
			.GroupBy(x => x.TagId)
			.Select(g => new { TagId = g.Key, Count = g.Count() })
			.ToDictionaryAsync(x => x.TagId, x => x.Count);

		var tagsByCategory = allTags.ToLookup(x => x.TagCategoryId);

		this._tagCategories.Clear();
		this._tagsById.Clear();
		this._tags.Clear();

		var tags = new List<ITagModel>();

		var noCategoryModel = this._tagModelFactory.CreateCategory(null);
		this.NoCategory = noCategoryModel;
		this.PopulateCategoryTags(noCategoryModel, tagsByCategory[null], tagUsageCounts);
		this._tagCategories.Add(noCategoryModel);
		tags.AddRange(noCategoryModel.Tags);

		foreach (var categoryEntity in tagCategories) {
			var categoryModel = this._tagModelFactory.CreateCategory(categoryEntity);
			this.PopulateCategoryTags(categoryModel, tagsByCategory[categoryEntity.TagCategoryId], tagUsageCounts);
			this._tagCategories.Add(categoryModel);
			tags.AddRange(categoryModel.Tags);
		}

		foreach (var tag in tags) {
			this._tagsById[tag.TagId] = tag;
		}
		this._tags.AddRange(tags);
		this.SyncSavedFilters();
	}

	/// <summary>
	/// 保存されているフィルター条件の中のタグの名前を、今のタグに合わせます。
	/// </summary>
	private void SyncSavedFilters() {
		if (this._searchDefinitions is { } searchDefinitions) {
			TagFilterItemObject.SyncWithTags(searchDefinitions.FilteringConditions, this._tags);
		}
	}

	/// <summary>
	/// 指定されたカテゴリーモデルへタグを使用回数降順・同件数時はタグID昇順で登録します。
	/// </summary>
	/// <param name="categoryModel">登録先のカテゴリーモデル</param>
	/// <param name="categoryTags">カテゴリーに所属するタグエンティティ一覧</param>
	/// <param name="tagUsageCounts">タグIDごとの使用回数辞書</param>
	private void PopulateCategoryTags(ITagCategoryModel categoryModel, IEnumerable<Tag> categoryTags, IReadOnlyDictionary<int, int> tagUsageCounts) {
		var orderedTags = categoryTags
			.OrderByDescending(t => tagUsageCounts.GetValueOrDefault(t.TagId))
			.ThenBy(t => t.TagId)
			.Select(t => this._tagModelFactory.Create(t, categoryModel, tagUsageCounts.GetValueOrDefault(t.TagId)));
		categoryModel.AddTagRange(orderedTags);
	}
}