using System.Collections;
using System.Collections.Specialized;
using MediaDeck.Common.Collections;
using MediaDeck.Common.Extensions;
using ObservableCollections;
using Shouldly;

namespace MediaDeck.Core.Tests.Common;

/// <summary>
/// <see cref="ResetOnRangeNotifyCollectionChangedList{T}"/> のコレクション契約・読み取り操作・変更通知を検証する単体テスト。
/// </summary>
public sealed class ResetOnRangeNotifyCollectionChangedListTests {
	/// <summary>
	/// コンストラクタに <c>null</c> を渡した場合に <see cref="ArgumentNullException"/> をスローすることを検証します。
	/// </summary>
	[Fact]
	public void Constructor_NullSource_ThrowsArgumentNullException() {
		Should.Throw<ArgumentNullException>(() => new ResetOnRangeNotifyCollectionChangedList<int>(null!));
	}

	/// <summary>
	/// 参照系プロパティ・インデクサー・検索・コピー・列挙（値型および参照型）が正しく動作することを検証します。
	/// </summary>
	[Fact]
	public void ReadOperations_ValueAndReferenceTypes_BehaveCorrectly() {
		var intSource = new ObservableList<int> { 10, 20, 30 };
		using var intView = intSource.ToNotifyCollectionChangedResetOnRange();
		var intIList = (IList)intView;

		intView.Count.ShouldBe(3);
		intView.IsReadOnly.ShouldBeTrue();
		intView.IsFixedSize.ShouldBeFalse();
		intView.IsSynchronized.ShouldBeFalse();
		intView.SyncRoot.ShouldBeSameAs(intSource.SyncRoot);
		intView[1].ShouldBe(20);
		intIList[2].ShouldBe(30);

		intView.Contains(20).ShouldBeTrue();
		intView.Contains(99).ShouldBeFalse();
		intIList.Contains(10).ShouldBeTrue();
		intIList.Contains(null).ShouldBeFalse();
		intIList.Contains("invalid").ShouldBeFalse();

		intView.IndexOf(30).ShouldBe(2);
		intView.IndexOf(99).ShouldBe(-1);
		intIList.IndexOf(10).ShouldBe(0);
		intIList.IndexOf(null).ShouldBe(-1);
		intIList.IndexOf("invalid").ShouldBe(-1);

		var typedDest = new int[4];
		intView.CopyTo(typedDest, 1);
		typedDest.ShouldBe([0, 10, 20, 30]);

		Should.Throw<ArgumentNullException>(() => intIList.CopyTo(null!, 0));

		var untypedSame = new int[3];
		intIList.CopyTo(untypedSame, 0);
		untypedSame.ShouldBe([10, 20, 30]);

		var objectDest = new object?[4];
		intIList.CopyTo(objectDest, 1);
		objectDest.ShouldBe([null, 10, 20, 30]);

		intView.ToList().ShouldBe([10, 20, 30]);
		var enumerated = new List<object?>();
		foreach (var item in (IEnumerable)intView) {
			enumerated.Add(item);
		}
		enumerated.ShouldBe([10, 20, 30]);

		// 参照型での null 要素に対する Contains(object?) / IndexOf(object?)
		var refSource = new ObservableList<string?> { "a", null, "b" };
		using var refView = refSource.ToNotifyCollectionChangedResetOnRange();

		((IList)refView).Contains(null).ShouldBeTrue();
		((IList)refView).IndexOf(null).ShouldBe(1);
		((IList)refView).Contains(123).ShouldBeFalse();
		((IList)refView).IndexOf(123).ShouldBe(-1);

		var noNullSource = new ObservableList<string?> { "a", "b" };
		using var noNullView = noNullSource.ToNotifyCollectionChangedResetOnRange();
		((IList)noNullView).Contains(null).ShouldBeFalse();
		((IList)noNullView).IndexOf(null).ShouldBe(-1);
	}

	/// <summary>
	/// 読み取り専用ビューに対するすべての変更系操作が <see cref="NotSupportedException"/> をスローすることを検証します。
	/// </summary>
	[Fact]
	public void MutatingOperations_ThrowNotSupportedException() {
		var source = new ObservableList<string> { "a", "b" };
		using var view = source.ToNotifyCollectionChangedResetOnRange();
		var nonGenericList = (IList)view;

		Should.Throw<NotSupportedException>(() => view[0] = "x");
		Should.Throw<NotSupportedException>(() => nonGenericList[0] = "x");
		Should.Throw<NotSupportedException>(() => view.Add("c"));
		Should.Throw<NotSupportedException>(() => nonGenericList.Add("c"));
		Should.Throw<NotSupportedException>(() => view.Clear());
		Should.Throw<NotSupportedException>(() => view.Insert(0, "c"));
		Should.Throw<NotSupportedException>(() => nonGenericList.Insert(0, "c"));
		Should.Throw<NotSupportedException>(() => view.Remove("a"));
		Should.Throw<NotSupportedException>(() => nonGenericList.Remove("a"));
		Should.Throw<NotSupportedException>(() => view.RemoveAt(0));
	}

	/// <summary>
	/// Add / AddRange / Remove / RemoveRange / Replace / Move / Clear / Dispose における通知動作を検証します。
	/// </summary>
	[Fact]
	public void Notifications_AllActionsAndDisposeBehavior_RaiseExpectedEvents() {
		var source = new ObservableList<int>();
		using var view = source.ToNotifyCollectionChangedResetOnRange();

		var collectionEvents = new List<NotifyCollectionChangedEventArgs>();
		var propertyNames = new List<string?>();
		view.CollectionChanged += (_, e) => collectionEvents.Add(e);
		view.PropertyChanged += (_, e) => propertyNames.Add(e.PropertyName);

		// 単一 Add
		source.Add(1);
		collectionEvents.Single().Action.ShouldBe(NotifyCollectionChangedAction.Add);
		collectionEvents.Single().NewItems!.Cast<int>().ShouldBe([1]);
		propertyNames.ShouldBe([nameof(view.Count), "Item[]"]);

		// 空 AddRange は通知なし
		collectionEvents.Clear();
		propertyNames.Clear();
		source.AddRange([]);
		collectionEvents.ShouldBeEmpty();
		propertyNames.ShouldBeEmpty();

		// 複数 AddRange -> Reset
		source.AddRange([2, 3, 4]);
		collectionEvents.Single().Action.ShouldBe(NotifyCollectionChangedAction.Reset);
		propertyNames.ShouldBe([nameof(view.Count), "Item[]"]);

		// 単一 Replace -> Replace + Item[]
		collectionEvents.Clear();
		propertyNames.Clear();
		source[1] = 20;
		collectionEvents.Single().Action.ShouldBe(NotifyCollectionChangedAction.Replace);
		collectionEvents.Single().OldItems!.Cast<int>().ShouldBe([2]);
		collectionEvents.Single().NewItems!.Cast<int>().ShouldBe([20]);
		propertyNames.ShouldBe(["Item[]"]);

		// 単一 Move -> Move + Item[]
		collectionEvents.Clear();
		propertyNames.Clear();
		source.Move(0, 2);
		collectionEvents.Single().Action.ShouldBe(NotifyCollectionChangedAction.Move);
		collectionEvents.Single().OldStartingIndex.ShouldBe(0);
		collectionEvents.Single().NewStartingIndex.ShouldBe(2);
		propertyNames.ShouldBe(["Item[]"]);

		// 単一 Remove -> Remove + Count/Item[]
		collectionEvents.Clear();
		propertyNames.Clear();
		source.RemoveAt(0);
		collectionEvents.Single().Action.ShouldBe(NotifyCollectionChangedAction.Remove);
		propertyNames.ShouldBe([nameof(view.Count), "Item[]"]);

		// 複数 RemoveRange -> Reset + Count/Item[]
		collectionEvents.Clear();
		propertyNames.Clear();
		source.RemoveRange(0, 2);
		collectionEvents.Single().Action.ShouldBe(NotifyCollectionChangedAction.Reset);
		propertyNames.ShouldBe([nameof(view.Count), "Item[]"]);

		// Clear -> Reset + Count/Item[]
		collectionEvents.Clear();
		propertyNames.Clear();
		source.Clear();
		collectionEvents.Single().Action.ShouldBe(NotifyCollectionChangedAction.Reset);
		propertyNames.ShouldBe([nameof(view.Count), "Item[]"]);

		// Dispose は冪等で、Dispose 後は変更通知を発行しない
		collectionEvents.Clear();
		propertyNames.Clear();
		view.Dispose();
		view.Dispose();
		source.Add(100);
		collectionEvents.ShouldBeEmpty();
		propertyNames.ShouldBeEmpty();
	}
}