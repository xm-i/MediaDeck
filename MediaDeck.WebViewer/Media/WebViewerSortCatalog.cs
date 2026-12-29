using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Stores.Config.Model;
using MediaDeck.Composition.Stores.State.Model.Objects;

namespace MediaDeck.WebViewer.Media;

/// <summary>
/// 画面で選べる並べ替えの条件を、アプリ本体で定義したソート条件から作るカタログ
/// </summary>
/// <remarks>
/// アプリ本体でソート条件を追加・変更すると、サーバーを再起動しなくても次の要求から反映されます。
/// </remarks>
[Inject(InjectServiceLifetime.Singleton)]
internal sealed class WebViewerSortCatalog {
	private readonly SearchDefinitionsConfigModel _searchDefinitions;

	/// <summary>
	/// <see cref="WebViewerSortCatalog"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="searchDefinitions">フィルター・ソート条件の定義</param>
	public WebViewerSortCatalog(SearchDefinitionsConfigModel searchDefinitions) {
		this._searchDefinitions = searchDefinitions;
	}

	/// <summary>
	/// 画面で選べる並べ替えの条件を取得します。キーが 1 つもない条件は除きます。
	/// カスタムプロパティを使う条件も、Web ビューアでは並べ替えられないため除きます。
	/// </summary>
	/// <returns>並べ替えの条件の一覧（アプリ本体での並び順）</returns>
	public IReadOnlyList<WebViewerSortOption> GetOptions() {
		// アプリ本体の UI スレッドで変更される一覧のため、先に複製してから読む
		var sortConditions = this._searchDefinitions.SortConditions.ToArray();
		return [.. sortConditions
			.Select(x => new WebViewerSortOption(
				x.Id,
				x.DisplayName.Value ?? string.Empty,
				CreateKeys(x)))
			.Where(x => x.Keys.Count > 0 && x.Keys.All(k => k.Key != SortItemKey.CustomProperty))];
	}

	/// <summary>
	/// ソート条件から並べ替えのキーの一覧を作ります。
	/// </summary>
	/// <param name="sortCondition">ソート条件</param>
	/// <returns>並べ替えのキーの一覧（ソート条件での並び順）</returns>
	private static WebViewerSortKey[] CreateKeys(SortObject sortCondition) {
		// ソート条件と同じく UI スレッドで変更される一覧のため、先に複製してから読む
		var sortItems = sortCondition.SortItemObjects.ToArray();
		return [.. sortItems.Select(k => new WebViewerSortKey(k.SortItemKey, k.Direction))];
	}

	/// <summary>
	/// 指定した ID の並べ替えの条件のキーを取得します。
	/// </summary>
	/// <param name="id">ソート条件の ID</param>
	/// <returns>並べ替えのキーの一覧。見つからない場合は空（既定の並び順）</returns>
	public IReadOnlyList<WebViewerSortKey> FindKeys(Guid id) {
		return this.GetOptions().FirstOrDefault(x => x.Id == id)?.Keys ?? [];
	}
}