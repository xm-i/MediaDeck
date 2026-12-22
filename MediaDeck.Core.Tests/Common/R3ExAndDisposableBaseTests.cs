using System.Collections.Specialized;
using System.ComponentModel;
using MediaDeck.Common.Base;
using MediaDeck.Common.Extensions;
using MediaDeck.Core.Models.Files;
using MediaDeck.Core.Primitives;
using ObservableCollections;
using R3;
using Shouldly;

namespace MediaDeck.Core.Tests.Common;

/// <summary>
/// <see cref="R3Ex"/> および <see cref="DisposableBase"/> のリソース管理に関するテスト
/// </summary>
public class R3ExAndDisposableBaseTests {
	/// <summary>
	/// ToTwoWayBindableReactiveProperty に渡した CompositeDisposable が破棄された際、生成されたプロパティも破棄されることを検証します。
	/// </summary>
	[Fact]
	public void ToTwoWayBindableReactiveProperty_DisposesProperty_WhenCompositeDisposableDisposed() {
		var disposables = new CompositeDisposable();
		var source = new ReactiveProperty<string>("initial").AddTo(disposables);
		var target = source.ToTwoWayBindableReactiveProperty("initial", disposables);

		disposables.Dispose();

		// Dispose後はプロパティが破棄され、代入時に ObjectDisposedException がスローされること
		Should.Throw<ObjectDisposedException>(() => target.Value = "changed");
		source.Value.ShouldBe("initial");
	}

	/// <summary>
	/// ToTwoWayReactiveProperty に渡した CompositeDisposable が破棄された際、生成されたプロパティも破棄されることを検証します。
	/// </summary>
	[Fact]
	public void ToTwoWayReactiveProperty_DisposesProperty_WhenCompositeDisposableDisposed() {
		var disposables = new CompositeDisposable();
		var source = new ReactiveProperty<int>(1).AddTo(disposables);
		var target = source.ToTwoWayReactiveProperty(x => x.ToString(), int.Parse, "1", disposables);

		disposables.Dispose();

		// Dispose後はプロパティが破棄され、代入時に ObjectDisposedException がスローされること
		Should.Throw<ObjectDisposedException>(() => target.Value = "2");
		source.Value.ShouldBe(1);
	}

#if DEBUG
	private class TestDisposable : DisposableBase {
	}

	/// <summary>
	/// DisposableBase のインスタンスが Dispose された際、CreatedInstances から正しく削除されることを検証します。
	/// </summary>
	[Fact]
	public void DisposableBase_RemovesFromCreatedInstances_OnDispose() {
		var instance = new TestDisposable();

		DisposableBase.CreatedInstances.TryGetValue(typeof(TestDisposable), out var dict).ShouldBeTrue();
		dict!.Count.ShouldBeGreaterThan(0);

		instance.Dispose();

		dict.Count.ShouldBe(0);
	}
#endif

	/// <summary>
	/// 同じ処理の中で続けて届いた通知が 1 回にまとまり、その次の通知はまた流れることを検証します。
	/// </summary>
	[Fact]
	public void CoalesceOnCurrentContext_MergesBurstIntoSingleNotification() {
		using var context = new ManualSynchronizationContext();
		using var source = new Subject<int>();
		var count = 0;
		using var subscription = source.CoalesceOnCurrentContext().Subscribe(_ => count++);

		source.OnNext(1);
		source.OnNext(2);
		source.OnNext(3);
		count.ShouldBe(0);

		context.RunAll();
		count.ShouldBe(1);

		source.OnNext(4);
		context.RunAll();
		count.ShouldBe(2);
	}

	/// <summary>
	/// 後回しにしている間に購読を破棄した場合は、通知が流れないことを検証します。
	/// </summary>
	[Fact]
	public void CoalesceOnCurrentContext_DisposedWhileWaiting_DoesNotNotify() {
		using var context = new ManualSynchronizationContext();
		using var source = new Subject<int>();
		var count = 0;
		var subscription = source.CoalesceOnCurrentContext().Subscribe(_ => count++);

		source.OnNext(1);
		subscription.Dispose();
		context.RunAll();

		count.ShouldBe(0);
	}

	/// <summary>
	/// 同期コンテキストがない場合は、まとめずにその場で通知が流れることを検証します。
	/// </summary>
	[Fact]
	public void CoalesceOnCurrentContext_WithoutContext_NotifiesImmediately() {
		var original = SynchronizationContext.Current;
		SynchronizationContext.SetSynchronizationContext(null);
		try {
			using var source = new Subject<int>();
			var count = 0;
			using var subscription = source.CoalesceOnCurrentContext().Subscribe(_ => count++);

			source.OnNext(1);
			source.OnNext(2);

			count.ShouldBe(2);
		} finally {
			SynchronizationContext.SetSynchronizationContext(original);
		}
	}

	/// <summary>
	/// DetailSelectorModel が ModelBase を継承し、Dispose 時に子モデルも含めて破棄されることを検証します。
	/// </summary>
	[Fact]
	public void DetailSelectorModel_InheritsModelBase_AndDisposesPropertiesOnDispose() {
		var mockTagsManager = new Moq.Mock<MediaDeck.Composition.Interfaces.Tags.ITagsManager>();
		mockTagsManager.Setup(x => x.Tags).Returns(new ObservableCollections.ObservableList<MediaDeck.Composition.Interfaces.Tags.ITagModel>());
		var propertiesModel = new PropertiesDetailModel(null!, null!, null!, null!);
		var tagsModel = new TagsDetailModel(mockTagsManager.Object);
		var model = new DetailSelectorModel(propertiesModel, tagsModel);
		model.ShouldBeAssignableTo<ModelBase>();

		model.Dispose();

		// Dispose済み状態であることを検証
		model.DisposeState.ShouldBe(DisposeState.Disposed);
		propertiesModel.DisposeState.ShouldBe(DisposeState.Disposed);
		tagsModel.DisposeState.ShouldBe(DisposeState.Disposed);
	}

	private sealed class MockDisposableItem(int id) : IDisposable {
		public int Id { get; } = id;
		public bool IsDisposed {
			get; private set;
		}
		public void Dispose() {
			this.IsDisposed = true;
		}
	}

	/// <summary>
	/// コレクションから要素が削除された際、生成された要素が自動破棄されることを検証します。
	/// </summary>
	[Fact]
	public void CreateViewWithDisposal_DisposesItem_OnRemove() {
		var list = new ObservableList<int>();
		var view = list.CreateViewWithDisposal(x => new MockDisposableItem(x));

		list.Add(1);
		list.Add(2);

		var item1 = view.First(x => x.Id == 1);
		var item2 = view.First(x => x.Id == 2);

		item1.IsDisposed.ShouldBeFalse();
		item2.IsDisposed.ShouldBeFalse();

		list.Remove(1);

		item1.IsDisposed.ShouldBeTrue();
		item2.IsDisposed.ShouldBeFalse();

		view.Dispose();
	}

	/// <summary>
	/// コレクションが Clear された際、生成されたすべての要素が自動破棄されることを検証します。
	/// </summary>
	[Fact]
	public void CreateViewWithDisposal_DisposesAllItems_OnClear() {
		var list = new ObservableList<int>();
		var createdItems = new List<MockDisposableItem>();
		var view = list.CreateViewWithDisposal(x => {
			var item = new MockDisposableItem(x);
			createdItems.Add(item);
			return item;
		});

		list.Add(1);
		list.Add(2);
		list.Add(3);

		createdItems.Count.ShouldBe(3);
		createdItems.All(x => !x.IsDisposed).ShouldBeTrue();

		list.Clear();

		createdItems.All(x => x.IsDisposed).ShouldBeTrue();

		view.Dispose();
	}

	/// <summary>
	/// 要素が置換された際、置換前の要素が自動破棄されることを検証します。
	/// </summary>
	[Fact]
	public void CreateViewWithDisposal_DisposesOldItem_OnReplace() {
		var list = new ObservableList<int>();
		var view = list.CreateViewWithDisposal(x => new MockDisposableItem(x));

		list.Add(10);
		var oldItem = view.First();
		oldItem.IsDisposed.ShouldBeFalse();

		list[0] = 20;

		oldItem.IsDisposed.ShouldBeTrue();
		var newItem = view.First();
		newItem.Id.ShouldBe(20);
		newItem.IsDisposed.ShouldBeFalse();

		view.Dispose();
	}

	/// <summary>
	/// ビュー自身が破棄された際、現在保持されている要素がすべて破棄されることを検証します。
	/// </summary>
	[Fact]
	public void CreateViewWithDisposal_DisposesRemainingItems_OnViewDispose() {
		var list = new ObservableList<int>();
		var view = list.CreateViewWithDisposal(x => new MockDisposableItem(x));

		list.Add(1);
		list.Add(2);

		var item1 = view.First(x => x.Id == 1);
		var item2 = view.First(x => x.Id == 2);

		view.Dispose();

		item1.IsDisposed.ShouldBeTrue();
		item2.IsDisposed.ShouldBeTrue();
	}

	/// <summary>
	/// ToNotifyCollectionChangedWithDisposal で生成されたリストが破棄された際、親ビューと全要素も破棄されることを検証します。
	/// </summary>
	[Fact]
	public void ToNotifyCollectionChangedWithDisposal_DisposesParentViewAndItems_OnListDispose() {
		var list = new ObservableList<int>();
		var createdItems = new List<MockDisposableItem>();
		var view = list.CreateViewWithDisposal(x => {
			var item = new MockDisposableItem(x);
			createdItems.Add(item);
			return item;
		});

		var notifyList = view.ToNotifyCollectionChangedWithDisposal();

		list.Add(1);
		list.Add(2);

		createdItems.Count.ShouldBe(2);
		createdItems.All(x => !x.IsDisposed).ShouldBeTrue();

		notifyList.Dispose();

		createdItems.All(x => x.IsDisposed).ShouldBeTrue();
	}

	/// <summary>
	/// ValueCountPair の Dispose が内部の IDisposable 値を破棄することを検証します。
	/// </summary>
	[Fact]
	public void ValueCountPair_DisposesInnerValue_WhenDisposed() {
		var inner = new MockDisposableItem(42);
		var pair = new ValueCountPair<MockDisposableItem>(inner, 5);

		inner.IsDisposed.ShouldBeFalse();

		pair.Dispose();

		inner.IsDisposed.ShouldBeTrue();
	}

	/// <summary>
	/// AttachFilter および ResetFilter を呼び出しても、コレクション内に残存している要素が誤って破棄されないことを検証します。
	/// また、フィルター適用中に除外された要素がコレクションから削除された際にも正しく破棄されることを検証します。
	/// </summary>
	[Fact]
	public void CreateViewWithDisposal_DoesNotDisposeItems_OnAttachFilterAndResetFilter() {
		var list = new ObservableList<int>();
		var createdItems = new List<MockDisposableItem>();
		var view = list.CreateViewWithDisposal(x => {
			var item = new MockDisposableItem(x);
			createdItems.Add(item);
			return item;
		});

		list.Add(1);
		list.Add(2);
		list.Add(3);

		// フィルター適用（Reset イベントが発火する）
		view.AttachFilter(x => x % 2 == 1);

		// 全ての要素が破棄されていないこと
		createdItems.Count.ShouldBe(3);
		createdItems.All(x => !x.IsDisposed).ShouldBeTrue();
		view.Count.ShouldBe(2);

		// フィルターで除外されている要素 (2) を削除した場合も破棄されること
		var item2 = createdItems.First(x => x.Id == 2);
		list.Remove(2);
		item2.IsDisposed.ShouldBeTrue();

		// フィルターリセット時も残存要素 (1, 3) は破棄されないこと
		view.ResetFilter();
		createdItems.Where(x => x.Id != 2).All(x => !x.IsDisposed).ShouldBeTrue();

		view.Dispose();
		createdItems.All(x => x.IsDisposed).ShouldBeTrue();
	}

	/// <summary>
	/// <see cref="DisposableLock"/> で読み取り・書き込みロックの取得と解放後に再取得できることを検証します。
	/// </summary>
	[Fact]
	public void DisposableLock_ReadAndWriteLock_ShouldAcquireReleaseAndReacquire() {
		using var disposableLock = new DisposableLock(LockRecursionPolicy.NoRecursion);

		Should.NotThrow(() => {
			using (disposableLock.DisposableEnterReadLock()) {
			}

			using (disposableLock.DisposableEnterWriteLock()) {
			}

			using (disposableLock.DisposableEnterReadLock()) {
			}
		});
	}

	/// <summary>
	/// <see cref="DisposableLock"/> でロックハンドルの二重 Dispose が安全であり、後続のロック取得を妨げないことを検証します。
	/// </summary>
	[Fact]
	public void DisposableLock_DoubleDisposeOfLockHandle_ShouldBeSafe() {
		using var disposableLock = new DisposableLock(LockRecursionPolicy.NoRecursion);

		using (var writeLock = disposableLock.DisposableEnterWriteLock()) {
			writeLock.Dispose();
			Should.NotThrow(() => writeLock.Dispose());
		}

		Should.NotThrow(() => {
			using var readLock = disposableLock.DisposableEnterReadLock();
		});
	}

	/// <summary>
	/// <see cref="DisposableLock.Dispose"/> の二重呼び出しおよび Dispose 後のロック取得が例外を投げないことを検証します。
	/// </summary>
	[Fact]
	public void DisposableLock_AfterDispose_ShouldNotThrowOnAcquireOrDoubleDispose() {
		using var disposableLock = new DisposableLock(LockRecursionPolicy.NoRecursion);

		disposableLock.Dispose();
		Should.NotThrow(() => disposableLock.Dispose());

		Should.NotThrow(() => {
			using var readLock = disposableLock.DisposableEnterReadLock();
			using var writeLock = disposableLock.DisposableEnterWriteLock();
		});
	}

	/// <summary>
	/// <see cref="MediaDeck.Common.Collections.DisposingNotifyCollectionChangedSynchronizedViewList{TView}"/> の
	/// <c>CollectionChanged</c> および <c>PropertyChanged</c> イベントの <c>sender</c> がラッパー自身であることを検証します。
	/// </summary>
	[Fact]
	public void ToNotifyCollectionChangedWithDisposal_EventsHaveWrapperAsSender_AndRespectDisposeAndUnsubscribe() {
		var list = new ObservableList<int>();
		var view = list.CreateViewWithDisposal(x => new MockDisposableItem(x));
		var notifyList = view.ToNotifyCollectionChangedWithDisposal();

		var collectionSenders = new List<object?>();
		var collectionActions = new List<NotifyCollectionChangedAction>();
		var propertySenders = new List<object?>();
		var propertyNames = new List<string?>();

		NotifyCollectionChangedEventHandler onCollectionChanged = (sender, e) => {
			collectionSenders.Add(sender);
			collectionActions.Add(e.Action);
		};
		PropertyChangedEventHandler onPropertyChanged = (sender, e) => {
			propertySenders.Add(sender);
			propertyNames.Add(e.PropertyName);
		};

		notifyList.CollectionChanged += onCollectionChanged;
		notifyList.PropertyChanged += onPropertyChanged;

		list.Add(1);
		list.AddRange([2, 3]);
		list.Remove(2);
		list.Clear();

		collectionActions.ShouldNotBeEmpty();
		propertyNames.ShouldContain("Count");
		collectionSenders.All(s => ReferenceEquals(s, notifyList)).ShouldBeTrue();
		propertySenders.All(s => ReferenceEquals(s, notifyList)).ShouldBeTrue();

		// 購読解除後は通知されないこと
		collectionSenders.Clear();
		collectionActions.Clear();
		propertySenders.Clear();
		propertyNames.Clear();

		notifyList.CollectionChanged -= onCollectionChanged;
		notifyList.PropertyChanged -= onPropertyChanged;

		list.Add(10);
		collectionActions.ShouldBeEmpty();
		propertyNames.ShouldBeEmpty();

		// 再登録後は再びラッパー自身を sender として通知されること
		notifyList.CollectionChanged += onCollectionChanged;
		notifyList.PropertyChanged += onPropertyChanged;

		list.Add(20);
		collectionActions.ShouldBe([NotifyCollectionChangedAction.Add]);
		propertyNames.ShouldContain("Count");
		collectionSenders.All(s => ReferenceEquals(s, notifyList)).ShouldBeTrue();
		propertySenders.All(s => ReferenceEquals(s, notifyList)).ShouldBeTrue();

		// Dispose 後はソース変更で通知されず、Dispose 後の購読操作も安全であること
		notifyList.Dispose();
		collectionActions.Clear();
		propertyNames.Clear();

		list.Add(30);
		collectionActions.ShouldBeEmpty();
		propertyNames.ShouldBeEmpty();

		Should.NotThrow(() => {
			notifyList.CollectionChanged += onCollectionChanged;
			notifyList.PropertyChanged += onPropertyChanged;
			notifyList.CollectionChanged -= onCollectionChanged;
			notifyList.PropertyChanged -= onPropertyChanged;
		});
	}
}