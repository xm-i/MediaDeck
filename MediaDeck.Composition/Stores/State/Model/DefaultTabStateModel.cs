using GenJsonConfig.Attributes;
using MediaDeck.Composition.Enum;

namespace MediaDeck.Composition.Stores.State.Model;

/// <summary>
/// 新規タブのデフォルト状態テンプレート（Singleton）
/// </summary>
[Inject(InjectServiceLifetime.Singleton)]
[GenerateJsonConfigDto]
public class DefaultTabStateModel(SearchStateModel searchState, ViewerStateModel viewerState) {
	/// <summary>
	/// 検索状態テンプレート
	/// </summary>
	public SearchStateModel SearchState {
		get;
		set;
	} = searchState;

	/// <summary>
	/// ビューワー状態テンプレート
	/// </summary>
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
}