using System.Collections.Specialized;
using MediaDeck.Common.Extensions;
using ObservableCollections;
using Shouldly;

namespace MediaDeck.Core.Tests.Common;

/// <summary>
/// <see cref="ObservableCollectionsEx"/> の単体テスト。
/// </summary>
public sealed class ObservableCollectionsExTests {
	/// <summary>
	/// すでにある要素を作り直さずに、追加・削除・移動だけで一覧と同じ並びにすることを検証します。
	/// </summary>
	/// <param name="before">元の並び</param>
	/// <param name="after">合わせる並び</param>
	[Theory]
	[InlineData(new int[0], new[] { 1, 2 })]
	[InlineData(new[] { 1, 2, 3 }, new[] { 3, 1, 2 })]
	[InlineData(new[] { 1, 2, 3 }, new[] { 2, 4, 1 })]
	[InlineData(new[] { 1, 2 }, new int[0])]
	public void SyncWith_KeepsExistingItems(int[] before, int[] after) {
		var list = new ObservableList<Item>(before.Select(x => new Item(x)));
		var originals = list.ToDictionary(x => x.Id);

		var removedItems = list.SyncWith(after, (item, id) => item.Id == id, id => new Item(id), (item, _) => item.UpdateCount++);

		list.Select(x => x.Id).ShouldBe(after);
		removedItems.Select(x => x.Id).ShouldBe(before.Except(after));
		foreach (var item in list) {
			if (originals.TryGetValue(item.Id, out var original)) {
				item.ShouldBeSameAs(original);
				item.UpdateCount.ShouldBe(1);
			} else {
				item.UpdateCount.ShouldBe(0);
			}
		}
	}

	/// <summary>
	/// 並びが同じなら、一覧の変更を通知しないことを検証します。
	/// </summary>
	[Fact]
	public void SyncWith_SameOrder_RaisesNoChange() {
		var list = new ObservableList<Item>([new Item(1), new Item(2)]);
		var actions = new List<NotifyCollectionChangedAction>();
		list.CollectionChanged += (in e) => actions.Add(e.Action);

		list.SyncWith([1, 2], (item, id) => item.Id == id, id => new Item(id), (_, _) => { }).ShouldBeEmpty();

		actions.ShouldBeEmpty();
	}

	/// <summary>
	/// テスト用の要素。
	/// </summary>
	/// <param name="id">ID</param>
	private sealed class Item(int id) {
		/// <summary>
		/// ID
		/// </summary>
		public int Id {
			get;
		} = id;

		/// <summary>
		/// 更新された回数
		/// </summary>
		public int UpdateCount {
			get;
			set;
		}
	}
}