using MediaDeck.Common.Base;
using MediaDeck.Composition.Stores.Config.Model;
using MediaDeck.Composition.Stores.State.Model.Objects;
using MediaDeck.Core.Stores.Config;

namespace MediaDeck.Core.Models.Files.Sort;

/// <summary>
/// ソートマネージャー
/// </summary>
[Inject(InjectServiceLifetime.Singleton)]
public class SortManager : ModelBase {
	private readonly IConfigStore _configStore;
	private readonly SearchDefinitionsConfigModel _searchDefinitions;

	public SortManager(IConfigStore configStore, SearchDefinitionsConfigModel searchDefinitions) {
		this._configStore = configStore;
		this._searchDefinitions = searchDefinitions;
		this.SortConditions = searchDefinitions.SortConditions;
	}

	/// <summary>
	/// ソート条件リスト
	/// </summary>
	public ObservableList<SortObject> SortConditions {
		get;
	}

	/// <summary>
	/// 保存
	/// </summary>
	public void Save() {
		this._configStore.Save();
	}

	/// <summary>
	/// ソート条件追加
	/// </summary>
	public void AddCondition() {
		var so = this._searchDefinitions.AddSortCondition();
	}

	/// <summary>
	/// ソート条件削除
	/// </summary>
	/// <param name="sortObject">削除するソート条件</param>
	public void RemoveCondition(SortObject sortObject) {
		this._searchDefinitions.RemoveSortCondition(sortObject);
	}

	/// <summary>
	/// 指定した位置のソート条件を新しい位置へ移動します。
	/// </summary>
	/// <param name="oldIndex">移動元のインデックス。</param>
	/// <param name="newIndex">移動先のインデックス。</param>
	public void MoveCondition(int oldIndex, int newIndex) {
		this._searchDefinitions.MoveSortCondition(oldIndex, newIndex);
	}
}