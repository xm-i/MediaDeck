using GenJsonConfig.Attributes;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces;
using MediaDeck.Composition.Stores.State.Model.Objects;
using Microsoft.Extensions.DependencyInjection;

namespace MediaDeck.Composition.Stores.Config.Model;

/// <summary>
/// フィルター・ソート条件の定義リスト（アプリ全体で共有）
/// </summary>
[Inject(InjectServiceLifetime.Singleton)]
[GenerateJsonConfigDto]
public class SearchDefinitionsConfigModel {
	private readonly IServiceProvider _serviceProvider;
	private readonly IStringProvider _stringProvider;

	/// <summary>
	/// グルーピングキーの既定表示順を取得します。
	/// </summary>
	public static IReadOnlyList<GroupKey> DefaultGroupKeyOrder {
		get;
	} = [
		GroupKey.None,
		GroupKey.CreationTime,
		GroupKey.ModifiedTime,
		GroupKey.RegisteredTime,
		GroupKey.Folder,
		GroupKey.MediaType,
		GroupKey.Rate,
		GroupKey.FileSize,
		GroupKey.Resolution,
		GroupKey.Extension,
		GroupKey.Duration,
		GroupKey.TakenTime,
	];

	/// <summary>
	/// フィルター条件リスト
	/// </summary>
	public ObservableList<FilterObject> FilteringConditions {
		get;
	} = [];

	/// <summary>
	/// ソート条件リスト
	/// </summary>
	public ObservableList<SortObject> SortConditions {
		get;
	}

	/// <summary>
	/// グループ化キーの表示順リスト
	/// </summary>
	public ObservableList<GroupKey> GroupKeyOrder {
		get;
	} = [.. DefaultGroupKeyOrder];

	public SearchDefinitionsConfigModel(IServiceProvider serviceProvider, IStringProvider stringProvider) {
		this._serviceProvider = serviceProvider;
		this._stringProvider = stringProvider;
		(string, SortItemKey[])[] sc = [
			(stringProvider.GetString("Sort_FilePath"), [SortItemKey.FilePath]),
			(stringProvider.GetString("Sort_ModifiedTime"), [SortItemKey.ModifiedTime]),
			(stringProvider.GetString("Sort_Rate"), [SortItemKey.Rate]),
			(stringProvider.GetString("Sort_UsageCount"), [SortItemKey.UsageCount]),
			(stringProvider.GetString("Sort_FileSize"), [SortItemKey.FileSize]),
			(stringProvider.GetString("Sort_Random"), [SortItemKey.Random])
		];
		this.SortConditions = [
			.. sc.Select(x => {
				var model = serviceProvider.GetRequiredService<SortObject>();
				model.DisplayName.Value = x.Item1;
				model.SortItemObjects.AddRange(x.Item2.Select(sik => new SortItemObject() { SortItemKey = sik }));
				return model;
			})
		];
	}

	/// <summary>
	/// 新しいソート条件を追加します。
	/// </summary>
	/// <returns>追加されたソート条件オブジェクト。</returns>
	public SortObject AddSortCondition() {
		var so = this._serviceProvider.GetRequiredService<SortObject>();
		this.SortConditions.Add(so);
		return so;
	}

	/// <summary>
	/// 指定したソート条件を削除します。
	/// </summary>
	/// <param name="sortObject">削除対象のソート条件オブジェクト。</param>
	public void RemoveSortCondition(SortObject sortObject) {
		for (var i = 0; i < this.SortConditions.Count; i++) {
			if (ReferenceEquals(this.SortConditions[i], sortObject)) {
				this.SortConditions.RemoveAt(i);
				return;
			}
		}
		this.SortConditions.Remove(sortObject);
	}

	/// <summary>
	/// 新しいフィルター条件を追加します。
	/// </summary>
	/// <returns>追加されたフィルター条件オブジェクト。</returns>
	public FilterObject AddFilteringCondition() {
		var fo = this._serviceProvider.GetRequiredService<FilterObject>();
		this.FilteringConditions.Add(fo);
		return fo;
	}

	/// <summary>
	/// 指定したフィルター条件を削除します。
	/// </summary>
	/// <param name="filterObject">削除対象のフィルター条件オブジェクト。</param>
	public void RemoveFilteringCondition(FilterObject filterObject) {
		this.FilteringConditions.Remove(filterObject);
	}

	/// <summary>
	/// 指定した位置のフィルター条件を新しい位置へ移動します。
	/// </summary>
	/// <param name="oldIndex">移動元のインデックス。</param>
	/// <param name="newIndex">移動先のインデックス。</param>
	public void MoveFilteringCondition(int oldIndex, int newIndex) {
		if (oldIndex == newIndex ||
			oldIndex < 0 || oldIndex >= this.FilteringConditions.Count ||
			newIndex < 0 || newIndex >= this.FilteringConditions.Count) {
			return;
		}
		this.FilteringConditions.Move(oldIndex, newIndex);
	}

	/// <summary>
	/// 指定した位置のソート条件を新しい位置へ移動します。
	/// </summary>
	/// <param name="oldIndex">移動元のインデックス。</param>
	/// <param name="newIndex">移動先のインデックス。</param>
	public void MoveSortCondition(int oldIndex, int newIndex) {
		if (oldIndex == newIndex ||
			oldIndex < 0 || oldIndex >= this.SortConditions.Count ||
			newIndex < 0 || newIndex >= this.SortConditions.Count) {
			return;
		}
		this.SortConditions.Move(oldIndex, newIndex);
	}

	/// <summary>
	/// 指定した位置のグルーピングキーを新しい位置へ移動します。
	/// </summary>
	/// <param name="oldIndex">移動元のインデックス。</param>
	/// <param name="newIndex">移動先のインデックス。</param>
	public void MoveGroupKey(int oldIndex, int newIndex) {
		if (oldIndex == newIndex ||
			oldIndex < 0 || oldIndex >= this.GroupKeyOrder.Count ||
			newIndex < 0 || newIndex >= this.GroupKeyOrder.Count) {
			return;
		}
		this.GroupKeyOrder.Move(oldIndex, newIndex);
	}

	/// <summary>
	/// グルーピングキーの表示順リストから重複・未定義値を除外し、不足しているキーを末尾へ補完します。
	/// </summary>
	public void EnsureNormalizedGroupKeyOrder() {
		var normalized = new List<GroupKey>(DefaultGroupKeyOrder.Count);
		var seen = new HashSet<GroupKey>();

		foreach (var key in this.GroupKeyOrder) {
			if (System.Enum.IsDefined(key) && seen.Add(key)) {
				normalized.Add(key);
			}
		}

		foreach (var defaultKey in DefaultGroupKeyOrder) {
			if (seen.Add(defaultKey)) {
				normalized.Add(defaultKey);
			}
		}

		if (this.GroupKeyOrder.SequenceEqual(normalized)) {
			return;
		}

		this.GroupKeyOrder.Clear();
		foreach (var key in normalized) {
			this.GroupKeyOrder.Add(key);
		}
	}

	/// <summary>
	/// グルーピングキーの表示順を既定の順序へ戻します。
	/// </summary>
	public void ResetGroupKeyOrder() {
		this.EnsureNormalizedGroupKeyOrder();

		for (var targetIndex = 0; targetIndex < DefaultGroupKeyOrder.Count; targetIndex++) {
			var expectedKey = DefaultGroupKeyOrder[targetIndex];
			var currentIndex = this.GroupKeyOrder.IndexOf(expectedKey);
			if (currentIndex >= 0 && currentIndex != targetIndex) {
				this.GroupKeyOrder.Move(currentIndex, targetIndex);
			}
		}
	}
}