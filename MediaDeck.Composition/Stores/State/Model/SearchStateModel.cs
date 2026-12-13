using System.ComponentModel;
using GenJsonConfig.Attributes;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces.Files;

namespace MediaDeck.Composition.Stores.State.Model;

/// <summary>
/// タブ固有の検索選択状態
/// </summary>
[Inject(InjectServiceLifetime.Transient)]
[GenerateJsonConfigDto]
public class SearchStateModel {
	/// <summary>
	/// カレント検索条件
	/// </summary>
	public ObservableList<ISearchCondition> SearchCondition {
		get;
	} = [];

	/// <summary>
	/// カレントフィルター条件（複数選択：AND条件として適用される）
	/// </summary>
	public ReactiveProperty<Guid[]> CurrentFilteringConditions {
		get;
	} = new([]);

	/// <summary>
	/// カレントソート条件
	/// </summary>
	public ReactiveProperty<Guid?> CurrentSortCondition {
		get;
	} = new(null);

	/// <summary>
	/// 全体ソート方向
	/// </summary>
	public ReactiveProperty<ListSortDirection> SortDirection {
		get;
	} = new(ListSortDirection.Ascending);

	/// <summary>
	/// グルーピングキー
	/// </summary>
	public ReactiveProperty<GroupKey> GroupKey {
		get;
	} = new(Enum.GroupKey.None);

	/// <summary>
	/// グルーピングの並び順方向
	/// </summary>
	public ReactiveProperty<ListSortDirection> GroupDirection {
		get;
	} = new(ListSortDirection.Descending);

	/// <summary>
	/// フォルダグループ配下のファイルも検索結果に表示するかどうか。
	/// <c>false</c> の場合、配下のファイルはフォルダグループ自体にまとめられ、検索結果には表示されない。
	/// </summary>
	public ReactiveProperty<bool> ShowFolderGroupContents {
		get;
	} = new(false);

	/// <summary>
	/// 別の <see cref="SearchStateModel"/> から設定値をコピーします。
	/// </summary>
	/// <param name="source">コピー元のモデル</param>
	public void CopyFrom(SearchStateModel source) {
		this.CurrentSortCondition.Value = source.CurrentSortCondition.Value;
		this.SortDirection.Value = source.SortDirection.Value;
		this.GroupKey.Value = source.GroupKey.Value;
		this.GroupDirection.Value = source.GroupDirection.Value;
		this.ShowFolderGroupContents.Value = source.ShowFolderGroupContents.Value;
		this.CurrentFilteringConditions.Value = [.. source.CurrentFilteringConditions.Value];
	}
}