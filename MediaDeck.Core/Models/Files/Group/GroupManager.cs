using MediaDeck.Common.Base;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Stores.Config.Model;
using MediaDeck.Core.Stores.Config;

namespace MediaDeck.Core.Models.Files.Group;

/// <summary>
/// グループ化項目の表示順を管理するモデル。
/// </summary>
[Inject(InjectServiceLifetime.Singleton)]
public class GroupManager : ModelBase {
	private readonly IConfigStore _configStore;
	private readonly SearchDefinitionsConfigModel _searchDefinitions;

	/// <summary>
	/// <see cref="GroupManager"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="configStore">設定ストア。</param>
	/// <param name="searchDefinitions">検索定義設定モデル。</param>
	public GroupManager(IConfigStore configStore, SearchDefinitionsConfigModel searchDefinitions) {
		this._configStore = configStore;
		this._searchDefinitions = searchDefinitions;
		searchDefinitions.EnsureNormalizedGroupKeyOrder();
		this.GroupKeyOrder = searchDefinitions.GroupKeyOrder;
	}

	/// <summary>
	/// グループ化キーの表示順リストを取得します。
	/// </summary>
	public ObservableList<GroupKey> GroupKeyOrder {
		get;
	}

	/// <summary>
	/// 指定した位置のグループ化キーを新しい位置へ移動します。
	/// </summary>
	/// <param name="oldIndex">移動元のインデックス。</param>
	/// <param name="newIndex">移動先のインデックス。</param>
	public void MoveGroupKey(int oldIndex, int newIndex) {
		this._searchDefinitions.MoveGroupKey(oldIndex, newIndex);
	}

	/// <summary>
	/// グループ化キーの表示順を既定の順序へ戻します。
	/// </summary>
	public void ResetOrder() {
		this._searchDefinitions.ResetGroupKeyOrder();
	}

	/// <summary>
	/// 変更内容を設定ファイルへ保存します。
	/// </summary>
	public void Save() {
		this._configStore.Save();
	}
}