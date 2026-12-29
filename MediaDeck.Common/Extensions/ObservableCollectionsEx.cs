using MediaDeck.Common.Collections;
using ObservableCollections;

namespace MediaDeck.Common.Extensions;

/// <summary>
/// <see cref="ObservableCollections"/> に対する拡張メソッドを提供します。
/// </summary>
public static class ObservableCollectionsEx {
	/// <summary>
	/// 要素が削除・置換・クリア・破棄された際に <see cref="IDisposable"/> を自動破棄する同期ビューを生成します。
	/// </summary>
	/// <typeparam name="TSource">ソース要素の型</typeparam>
	/// <typeparam name="TView">ビュー要素の型</typeparam>
	/// <param name="source">ソースコレクション</param>
	/// <param name="transform">変換関数</param>
	/// <returns>要素自動破棄つき同期ビュー</returns>
	public static ISynchronizedView<TSource, TView> CreateViewWithDisposal<TSource, TView>(
		this IObservableCollection<TSource> source,
		Func<TSource, TView> transform) {
		ArgumentNullException.ThrowIfNull(source);
		ArgumentNullException.ThrowIfNull(transform);
		var view = source.CreateView(transform);
		return new DisposingSynchronizedView<TSource, TView>(view);
	}

	/// <summary>
	/// 既存の <see cref="ISynchronizedView{T, TView}"/> に対して、要素が削除・置換・クリア・破棄された際に <see cref="IDisposable"/> を自動破棄するラッパーを適用します。
	/// </summary>
	/// <typeparam name="TSource">ソース要素の型</typeparam>
	/// <typeparam name="TView">ビュー要素の型</typeparam>
	/// <param name="view">対象の同期ビュー</param>
	/// <returns>要素自動破棄つき同期ビュー</returns>
	public static ISynchronizedView<TSource, TView> WithDisposal<TSource, TView>(
		this ISynchronizedView<TSource, TView> view) {
		ArgumentNullException.ThrowIfNull(view);
		if (view is DisposingSynchronizedView<TSource, TView>) {
			return view;
		}
		return new DisposingSynchronizedView<TSource, TView>(view);
	}

	/// <summary>
	/// 同期ビューから <see cref="INotifyCollectionChangedSynchronizedViewList{T}"/> を生成し、
	/// リストの破棄時に親ビュー（およびその要素）も連動して破棄するようにします。
	/// </summary>
	/// <typeparam name="TSource">ソース要素の型</typeparam>
	/// <typeparam name="TView">ビュー要素の型</typeparam>
	/// <param name="view">同期ビュー</param>
	/// <param name="dispatcher">イベントディスパッチャ</param>
	/// <returns>親ビュー連動破棄つき同期ビューリスト</returns>
	public static DisposingNotifyCollectionChangedSynchronizedViewList<TView> ToNotifyCollectionChangedWithDisposal<TSource, TView>(
		this ISynchronizedView<TSource, TView> view,
		ICollectionEventDispatcher dispatcher) {
		ArgumentNullException.ThrowIfNull(view);
		ArgumentNullException.ThrowIfNull(dispatcher);
		var inner = view.ToNotifyCollectionChanged(dispatcher);
		return new DisposingNotifyCollectionChangedSynchronizedViewList<TView>(inner, view);
	}

	/// <summary>
	/// 同期ビューから <see cref="DisposingNotifyCollectionChangedSynchronizedViewList{T}"/> を生成し、
	/// リストの破棄時に親ビュー（およびその要素）も連動して破棄するようにします。
	/// </summary>
	/// <typeparam name="TSource">ソース要素の型</typeparam>
	/// <typeparam name="TView">ビュー要素の型</typeparam>
	/// <param name="view">同期ビュー</param>
	/// <returns>親ビュー連動破棄つき同期ビューリスト</returns>
	public static DisposingNotifyCollectionChangedSynchronizedViewList<TView> ToNotifyCollectionChangedWithDisposal<TSource, TView>(
		this ISynchronizedView<TSource, TView> view) {
		ArgumentNullException.ThrowIfNull(view);
		var inner = view.ToNotifyCollectionChanged();
		return new DisposingNotifyCollectionChangedSynchronizedViewList<TView>(inner, view);
	}

	/// <summary>
	/// <see cref="ObservableList{T}"/> を、範囲操作時に単一の <see cref="System.Collections.Specialized.NotifyCollectionChangedAction.Reset"/> 通知へまとめる
	/// <see cref="System.Collections.Specialized.INotifyCollectionChanged"/> 対応リストビューへ変換します。
	/// </summary>
	/// <typeparam name="T">要素の型。</typeparam>
	/// <param name="source">変換元の <see cref="ObservableList{T}"/>。</param>
	/// <returns>変換後のビューリスト。</returns>
	public static ResetOnRangeNotifyCollectionChangedList<T> ToNotifyCollectionChangedResetOnRange<T>(
		this ObservableList<T> source) {
		ArgumentNullException.ThrowIfNull(source);
		return new ResetOnRangeNotifyCollectionChangedList<T>(source);
	}

	/// <summary>
	/// リストを、別の一覧と同じ内容・同じ順に合わせます。すでにある要素は作り直さず、追加・削除・移動だけを行います。
	/// </summary>
	/// <typeparam name="TItem">リストの要素の型。</typeparam>
	/// <typeparam name="TSource">合わせる一覧の要素の型。</typeparam>
	/// <param name="list">合わせるリスト。</param>
	/// <param name="sources">元になる一覧。</param>
	/// <param name="matches">リストの要素と、一覧の要素が同じものかどうかを判定する関数。</param>
	/// <param name="create">一覧にだけある要素から、リストの要素を作る関数。</param>
	/// <param name="update">両方にある要素を、一覧の内容に合わせる処理。</param>
	/// <returns>一覧にないため、リストから取り除いた要素。</returns>
	public static IReadOnlyList<TItem> SyncWith<TItem, TSource>(
		this ObservableList<TItem> list,
		IReadOnlyList<TSource> sources,
		Func<TItem, TSource, bool> matches,
		Func<TSource, TItem> create,
		Action<TItem, TSource> update) {
		ArgumentNullException.ThrowIfNull(list);
		ArgumentNullException.ThrowIfNull(sources);
		var removedItems = list.Where(item => !sources.Any(source => matches(item, source))).ToArray();
		foreach (var item in removedItems) {
			list.Remove(item);
		}
		for (var i = 0; i < sources.Count; i++) {
			var source = sources[i];
			var index = i;
			while (index < list.Count && !matches(list[index], source)) {
				index++;
			}
			if (index == list.Count) {
				list.Insert(i, create(source));
				continue;
			}
			if (index != i) {
				list.Move(index, i);
			}
			update(list[i], source);
		}
		return removedItems;
	}
}