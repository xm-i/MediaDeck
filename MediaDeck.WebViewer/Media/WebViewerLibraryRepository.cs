using System.Linq.Expressions;
using MediaDeck.Composition.Database;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces.Tags;
using MediaDeck.Composition.Stores.Config.Model;
using MediaDeck.Composition.Tables;
using MediaDeck.Core.Models.CustomProperties;
using MediaDeck.Core.Models.Files.Filter;

namespace MediaDeck.WebViewer.Media;

/// <summary>
/// 絞り込みに使うタグ・アルバム・フィルターの一覧を返すリポジトリ
/// </summary>
[Inject(InjectServiceLifetime.Singleton)]
internal sealed class WebViewerLibraryRepository {
	private readonly IDbContextFactory<MediaDeckDbContext> _dbFactory;
	private readonly ITagsManager _tagsManager;
	private readonly SearchDefinitionsConfigModel _searchDefinitions;
	private readonly CustomPropertiesManager _customProperties;

	/// <summary>
	/// <see cref="WebViewerLibraryRepository"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="dbFactory">DB コンテキストのファクトリー</param>
	/// <param name="tagsManager">タグマネージャー</param>
	/// <param name="searchDefinitions">フィルター・ソート条件の定義</param>
	/// <param name="customProperties">カスタムプロパティの設定</param>
	public WebViewerLibraryRepository(
		IDbContextFactory<MediaDeckDbContext> dbFactory,
		ITagsManager tagsManager,
		SearchDefinitionsConfigModel searchDefinitions,
		CustomPropertiesManager customProperties) {
		this._dbFactory = dbFactory;
		this._tagsManager = tagsManager;
		this._searchDefinitions = searchDefinitions;
		this._customProperties = customProperties;
	}

	/// <summary>
	/// すべてのタグを名前の順に取得します。
	/// </summary>
	/// <returns>タグの一覧</returns>
	public IReadOnlyList<WebViewerTag> GetTags() {
		// アプリ本体の UI スレッドで変更される一覧のため、先に複製してから読む
		return [.. this._tagsManager.Tags.ToArray()
			.OrderBy(x => x.TagName, StringComparer.CurrentCultureIgnoreCase)
			.Select(x => new WebViewerTag(x.TagId, x.TagName, x.ParentTagId, x.UsageCount.Value))];
	}

	/// <summary>
	/// アプリ本体で保存したフィルターを取得します。条件や名前がないものは除きます。
	/// </summary>
	/// <returns>フィルターの一覧（アプリ本体での並び順）</returns>
	public IReadOnlyList<WebViewerFilter> GetFilters() {
		// アプリ本体の UI スレッドで変更される一覧のため、先に複製してから読む
		return [.. this._searchDefinitions.FilteringConditions.ToArray()
			.Where(x => x.FilterItemObjects.Count > 0 && !string.IsNullOrWhiteSpace(x.DisplayName.Value))
			.Select(x => new WebViewerFilter(x.Id, x.DisplayName.Value))];
	}

	/// <summary>
	/// 指定した ID のフィルターの条件式を作ります。アプリ本体で削除されたフィルターは無視します。
	/// </summary>
	/// <param name="ids">フィルターの ID</param>
	/// <returns>条件式の一覧（AND で結ぶ）</returns>
	public IReadOnlyList<Expression<Func<MediaItem, bool>>> CreateFilterConditions(IReadOnlyCollection<Guid> ids) {
		if (ids.Count == 0) {
			return [];
		}
		return [.. this._searchDefinitions.FilteringConditions.ToArray()
			.Where(x => ids.Contains(x.Id))
			.SelectMany(x => x.FilterItemObjects.ToArray())
			.Select(x => FilterItemFactory.Create(x, this._tagsManager, this._customProperties).Condition)];
	}

	/// <summary>
	/// すべてのアルバムをパスの順に取得します。
	/// </summary>
	/// <param name="cancellationToken">キャンセルトークン</param>
	/// <returns>アルバムの一覧</returns>
	public async Task<IReadOnlyList<WebViewerAlbum>> GetAlbumsAsync(CancellationToken cancellationToken) {
		await using var db = await this._dbFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
		var albums = await db.Albums
			.AsNoTracking()
			.Select(x => new WebViewerAlbum(
				x.Path,
				x.MediaItemAlbums.Count(m => m.MediaItem.IsExists && m.MediaItem.MediaType != MediaType.FolderGroup),
				x.SmartSearchConditionJson != null))
			.ToListAsync(cancellationToken)
			.ConfigureAwait(false);
		return [.. albums.OrderBy(x => x.Path, StringComparer.CurrentCultureIgnoreCase)];
	}
}