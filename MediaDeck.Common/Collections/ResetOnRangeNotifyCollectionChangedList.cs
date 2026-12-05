using System.Collections;
using System.Collections.Specialized;
using System.ComponentModel;
using ObservableCollections;

namespace MediaDeck.Common.Collections;

/// <summary>
/// <see cref="ObservableList{T}"/> をラップし、単一要素の変更はそのまま通知し、
/// 複数要素の一括操作（範囲操作）は単一の <see cref="NotifyCollectionChangedAction.Reset"/> 通知にまとめて発行する
/// <see cref="INotifyCollectionChanged"/> 対応の読み取り専用ビュー。
/// </summary>
/// <typeparam name="T">要素の型。</typeparam>
public sealed class ResetOnRangeNotifyCollectionChangedList<T> : IList<T>, IReadOnlyList<T>, IList, INotifyCollectionChanged, INotifyPropertyChanged, IDisposable {
	private static readonly PropertyChangedEventArgs CountChangedArgs = new(nameof(Count));
	private static readonly PropertyChangedEventArgs IndexerChangedArgs = new("Item[]");
	private static readonly NotifyCollectionChangedEventArgs ResetChangedArgs = new(NotifyCollectionChangedAction.Reset);

	private readonly ObservableList<T> _source;
	private bool _isDisposed;

	/// <summary>
	/// <see cref="ResetOnRangeNotifyCollectionChangedList{T}"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="source">ラップ対象の <see cref="ObservableList{T}"/>。</param>
	public ResetOnRangeNotifyCollectionChangedList(ObservableList<T> source) {
		ArgumentNullException.ThrowIfNull(source);
		this._source = source;
		this._source.CollectionChanged += this.OnSourceCollectionChanged;
	}

	/// <inheritdoc />
	public event NotifyCollectionChangedEventHandler? CollectionChanged;

	/// <inheritdoc />
	public event PropertyChangedEventHandler? PropertyChanged;

	/// <inheritdoc />
	public T this[int index] {
		get {
			return this._source[index];
		}

		set {
			throw new NotSupportedException();
		}
	}

	/// <inheritdoc />
	object? IList.this[int index] {
		get {
			return this._source[index];
		}

		set {
			throw new NotSupportedException();
		}
	}

	/// <inheritdoc />
	public int Count {
		get {
			return this._source.Count;
		}
	}

	/// <inheritdoc />
	public bool IsReadOnly {
		get {
			return true;
		}
	}

	/// <inheritdoc />
	public bool IsFixedSize {
		get {
			return false;
		}
	}

	/// <inheritdoc />
	public bool IsSynchronized {
		get {
			return false;
		}
	}

	/// <inheritdoc />
	public object SyncRoot {
		get {
			return this._source.SyncRoot;
		}
	}

	/// <inheritdoc />
	public bool Contains(T item) {
		return this._source.Contains(item);
	}

	/// <inheritdoc />
	public bool Contains(object? value) {
		if (value is T typed) {
			return this._source.Contains(typed);
		}
		if (value is null && default(T) is null) {
			return this._source.Contains(default!);
		}
		return false;
	}

	/// <inheritdoc />
	public int IndexOf(T item) {
		return this._source.IndexOf(item);
	}

	/// <inheritdoc />
	public int IndexOf(object? value) {
		if (value is T typed) {
			return this._source.IndexOf(typed);
		}
		if (value is null && default(T) is null) {
			return this._source.IndexOf(default!);
		}
		return -1;
	}

	/// <inheritdoc />
	public void CopyTo(T[] array, int arrayIndex) {
		this._source.CopyTo(array, arrayIndex);
	}

	/// <inheritdoc />
	public void CopyTo(Array array, int index) {
		ArgumentNullException.ThrowIfNull(array);
		if (array is T[] typedArray) {
			this._source.CopyTo(typedArray, index);
			return;
		}
		for (var i = 0; i < this._source.Count; i++) {
			array.SetValue(this._source[i], index + i);
		}
	}

	/// <inheritdoc />
	public IEnumerator<T> GetEnumerator() {
		return this._source.GetEnumerator();
	}

	/// <inheritdoc />
	IEnumerator IEnumerable.GetEnumerator() {
		return this._source.GetEnumerator();
	}

	/// <inheritdoc />
	public void Add(T item) {
		throw new NotSupportedException();
	}

	/// <inheritdoc />
	public int Add(object? value) {
		throw new NotSupportedException();
	}

	/// <inheritdoc />
	public void Clear() {
		throw new NotSupportedException();
	}

	/// <inheritdoc />
	public void Insert(int index, T item) {
		throw new NotSupportedException();
	}

	/// <inheritdoc />
	public void Insert(int index, object? value) {
		throw new NotSupportedException();
	}

	/// <inheritdoc />
	public bool Remove(T item) {
		throw new NotSupportedException();
	}

	/// <inheritdoc />
	public void Remove(object? value) {
		throw new NotSupportedException();
	}

	/// <inheritdoc />
	public void RemoveAt(int index) {
		throw new NotSupportedException();
	}

	/// <inheritdoc />
	public void Dispose() {
		if (this._isDisposed) {
			return;
		}
		this._isDisposed = true;
		this._source.CollectionChanged -= this.OnSourceCollectionChanged;
	}

	/// <summary>
	/// ソースの <see cref="ObservableList{T}"/> の変更通知を変換し、範囲操作時は単一の <see cref="NotifyCollectionChangedAction.Reset"/> 通知を発行します。
	/// </summary>
	private void OnSourceCollectionChanged(in NotifyCollectionChangedEventArgs<T> e) {
		if (this._isDisposed) {
			return;
		}

		switch (e.Action) {
			case NotifyCollectionChangedAction.Add:
				if (e.IsSingleItem) {
					this.RaiseCountAndIndexerChanged();
					this.CollectionChanged?.Invoke(
						this,
						new NotifyCollectionChangedEventArgs(NotifyCollectionChangedAction.Add, e.NewItem, e.NewStartingIndex));
				} else if (e.NewItems.Length > 0) {
					this.RaiseCountAndIndexerChanged();
					this.CollectionChanged?.Invoke(this, ResetChangedArgs);
				}
				break;

			case NotifyCollectionChangedAction.Remove:
				if (e.IsSingleItem) {
					this.RaiseCountAndIndexerChanged();
					this.CollectionChanged?.Invoke(
						this,
						new NotifyCollectionChangedEventArgs(NotifyCollectionChangedAction.Remove, e.OldItem, e.OldStartingIndex));
				} else if (e.OldItems.Length > 0) {
					this.RaiseCountAndIndexerChanged();
					this.CollectionChanged?.Invoke(this, ResetChangedArgs);
				}
				break;

			case NotifyCollectionChangedAction.Replace:
				this.RaiseIndexerChanged();
				if (e.IsSingleItem) {
					this.CollectionChanged?.Invoke(
						this,
						new NotifyCollectionChangedEventArgs(NotifyCollectionChangedAction.Replace, e.NewItem, e.OldItem, e.NewStartingIndex));
				} else {
					this.CollectionChanged?.Invoke(this, ResetChangedArgs);
				}
				break;

			case NotifyCollectionChangedAction.Move:
				this.RaiseIndexerChanged();
				if (e.IsSingleItem) {
					this.CollectionChanged?.Invoke(
						this,
						new NotifyCollectionChangedEventArgs(NotifyCollectionChangedAction.Move, e.NewItem, e.NewStartingIndex, e.OldStartingIndex));
				} else {
					this.CollectionChanged?.Invoke(this, ResetChangedArgs);
				}
				break;

			case NotifyCollectionChangedAction.Reset:
				this.RaiseCountAndIndexerChanged();
				this.CollectionChanged?.Invoke(this, ResetChangedArgs);
				break;
		}
	}

	private void RaiseCountAndIndexerChanged() {
		this.PropertyChanged?.Invoke(this, CountChangedArgs);
		this.PropertyChanged?.Invoke(this, IndexerChangedArgs);
	}

	private void RaiseIndexerChanged() {
		this.PropertyChanged?.Invoke(this, IndexerChangedArgs);
	}
}