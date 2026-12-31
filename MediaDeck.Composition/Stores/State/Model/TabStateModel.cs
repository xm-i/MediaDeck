using GenJsonConfig.Attributes;
using MediaDeck.Composition.Enum;

namespace MediaDeck.Composition.Stores.State.Model;

/// <summary>
/// タブごとに独立する状態モデル
/// </summary>
[Inject(InjectServiceLifetime.Scoped)]
[GenerateJsonConfigDto]
public class TabStateModel(IServiceProvider serviceProvider, SearchStateModel searchState, ViewerStateModel viewerState) {
	/// <summary>
	/// タブ固有のDIスコープのサービスプロバイダー
	/// </summary>
	public IServiceProvider ServiceProvider {
		get;
	} = serviceProvider;
	/// <summary>
	/// タブの一意識別子
	/// </summary>
	public Guid TabId {
		get;
		set;
	} = Guid.NewGuid();

	/// <summary>
	/// タブの表示名
	/// </summary>
	public ReactiveProperty<string> DisplayName {
		get;
		set;
	} = new();

	public SearchStateModel SearchState {
		get;
		set;
	} = searchState;

	public ViewerStateModel ViewerState {
		get;
		set;
	} = viewerState;

	/// <summary>
	/// 現在選択されているリポジトリの種類
	/// </summary>
	public ReactiveProperty<RepositoryType> ActiveRepository {
		get;
		set;
	} = new(RepositoryType.Folder);

	/// <summary>
	/// 左ペインの幅
	/// </summary>
	public ReactiveProperty<double> LeftPaneWidth {
		get;
		set;
	} = new(250);

	/// <summary>
	/// 右ペインの幅
	/// </summary>
	public ReactiveProperty<double> RightPaneWidth {
		get;
		set;
	} = new(250);

	/// <summary>
	/// 左ペインを表示するかどうか（false のときは隠し、幅は <see cref="LeftPaneWidth"/> に残す）
	/// </summary>
	public ReactiveProperty<bool> IsLeftPaneOpen {
		get;
		set;
	} = new(true);

	/// <summary>
	/// 左ペインの上の段（フォルダ・アルバム・タグ・履歴）を開いているかどうか（<see cref="IsLeftPaneOpen"/> が false の間も、次に表示するときの値を残す）
	/// </summary>
	public ReactiveProperty<bool> IsRepositoryPaneOpen {
		get;
		set;
	} = new(true);

	/// <summary>
	/// 左ペインの下の段に、並べ替えを開いているかどうか（<see cref="IsLeftPaneOpen"/> が false の間も、次に表示するときの値を残す）
	/// </summary>
	public ReactiveProperty<bool> IsSortPaneOpen {
		get;
		set;
	} = new(false);

	/// <summary>
	/// 左ペインの下の段に、グループを開いているかどうか（<see cref="IsLeftPaneOpen"/> が false の間も、次に表示するときの値を残す）
	/// </summary>
	public ReactiveProperty<bool> IsGroupPaneOpen {
		get;
		set;
	} = new(false);

	/// <summary>
	/// 左ペインの下の段に、フィルターを開いているかどうか（<see cref="IsLeftPaneOpen"/> が false の間も、次に表示するときの値を残す）
	/// </summary>
	public ReactiveProperty<bool> IsFilterPaneOpen {
		get;
		set;
	} = new(false);

	/// <summary>
	/// 右ペイン（詳細）を表示するかどうか（false のときは隠し、幅は <see cref="RightPaneWidth"/> に残す）
	/// </summary>
	public ReactiveProperty<bool> IsRightPaneOpen {
		get;
		set;
	} = new(true);

	/// <summary>
	/// Repository ペインの高さ
	/// </summary>
	public ReactiveProperty<double> RepositoryPaneHeight {
		get;
		set;
	} = new(250);

	/// <summary>
	/// 詳細ペインの下段（タグ）の高さ
	/// </summary>
	public ReactiveProperty<double> DetailTagsPaneHeight {
		get;
		set;
	} = new(260);

	/// <summary>
	/// フォルダリポジトリのツリーで展開しているフォルダのパス一覧
	/// </summary>
	public ObservableList<string> ExpandedFolderPaths {
		get;
	} = [];

	/// <summary>
	/// アルバムリポジトリのツリーで展開しているアルバムのパス一覧
	/// </summary>
	public ObservableList<string> ExpandedAlbumPaths {
		get;
	} = [];

	/// <summary>
	/// 場所（住所）リポジトリのツリーで展開しているノードのパス一覧
	/// </summary>
	public ObservableList<string> ExpandedAddressPaths {
		get;
	} = [];

	/// <summary>
	/// 場所（住所）リポジトリのツリー表示の並び順
	/// </summary>
	public ReactiveProperty<AddressRepositorySortOrder> AddressRepositorySortOrder {
		get;
		set;
	} = new(Enum.AddressRepositorySortOrder.NorthToSouth);

	/// <summary>
	/// タグリポジトリのタグ一覧の並び順
	/// </summary>
	public ReactiveProperty<TagRepositorySortOrder> TagRepositorySortOrder {
		get;
		set;
	} = new(Enum.TagRepositorySortOrder.Count);

	/// <summary>
	/// タグリポジトリをカテゴリでグループ化して表示するかどうか
	/// </summary>
	public ReactiveProperty<bool> IsTagRepositoryGrouped {
		get;
		set;
	} = new(true);

	/// <summary>
	/// 閲覧履歴の一覧に、同じファイルを開いた回数だけ並べるかどうか（false のときは最後に開いた 1 件だけを並べる）
	/// </summary>
	public ReactiveProperty<bool> ShowViewHistoryDuplicates {
		get;
		set;
	} = new(false);

	/// <summary>
	///     デフォルトのタブ状態から設定値をコピーして初期化します。
	/// </summary>
	/// <param name="defaultTab">デフォルトのタブ状態モデル</param>
	public void ApplyDefaultState(DefaultTabStateModel defaultTab) {
		this.SearchState.CopyFrom(defaultTab.SearchState);
		this.ViewerState.CopyFrom(defaultTab.ViewerState);

		this.ActiveRepository.Value = defaultTab.ActiveRepository.Value;
		this.LeftPaneWidth.Value = defaultTab.LeftPaneWidth.Value;
		this.RightPaneWidth.Value = defaultTab.RightPaneWidth.Value;
		this.IsLeftPaneOpen.Value = defaultTab.IsLeftPaneOpen.Value;
		this.IsRepositoryPaneOpen.Value = defaultTab.IsRepositoryPaneOpen.Value;
		this.IsSortPaneOpen.Value = defaultTab.IsSortPaneOpen.Value;
		this.IsGroupPaneOpen.Value = defaultTab.IsGroupPaneOpen.Value;
		this.IsFilterPaneOpen.Value = defaultTab.IsFilterPaneOpen.Value;
		this.IsRightPaneOpen.Value = defaultTab.IsRightPaneOpen.Value;
		this.RepositoryPaneHeight.Value = defaultTab.RepositoryPaneHeight.Value;
		this.DetailTagsPaneHeight.Value = defaultTab.DetailTagsPaneHeight.Value;
		this.AddressRepositorySortOrder.Value = defaultTab.AddressRepositorySortOrder.Value;
		this.TagRepositorySortOrder.Value = defaultTab.TagRepositorySortOrder.Value;
		this.IsTagRepositoryGrouped.Value = defaultTab.IsTagRepositoryGrouped.Value;
		this.ShowViewHistoryDuplicates.Value = defaultTab.ShowViewHistoryDuplicates.Value;
	}
}