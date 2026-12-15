namespace MediaDeck.ViewModels.Panes.ViewerPanes;

/// <summary>
/// 詳細ビューアのプレビューコントロールをキー（メディア種別など）ごとにキャッシュして再利用するプール管理クラス。
/// </summary>
/// <typeparam name="TKey">プールの識別キー型。</typeparam>
/// <typeparam name="TView">管理するプレビュー View の型。</typeparam>
public sealed class DetailPreviewViewPool<TKey, TView>
	where TKey : notnull
	where TView : class {
	private readonly Dictionary<TKey, TView> _cache = [];
	private TKey? _activeKey;

	/// <summary>
	/// 現在アクティブな View を取得します。
	/// </summary>
	public TView? ActiveView {
		get;
		private set;
	}

	/// <summary>
	/// アクティブな View が存在するかどうかを取得します。
	/// </summary>
	public bool HasActiveView {
		get {
			return this.ActiveView != null;
		}
	}

	/// <summary>
	/// プール内にキャッシュされている View の数を取得します。
	/// </summary>
	public int CachedCount {
		get {
			return this._cache.Count;
		}
	}

	/// <summary>
	/// 指定されたキーに対応する View を取得または新規生成してアクティブ化します。
	/// 別のキーの View がアクティブだった場合は先に非アクティブ化します。
	/// </summary>
	/// <param name="key">識別キー。</param>
	/// <param name="factory">未キャッシュ時に新しい View を生成するファクトリ。</param>
	/// <param name="onAdded">新規生成した View をコンテナへ追加するコールバック。</param>
	/// <param name="onDeactivate">前のアクティブ View を非アクティブ化するコールバック。</param>
	/// <param name="onActivate">対象の View をアクティブ化するコールバック。</param>
	/// <returns>アクティブ化された View。</returns>
	public TView Activate(
		TKey key,
		Func<TView> factory,
		Action<TView> onAdded,
		Action<TView> onDeactivate,
		Action<TView> onActivate) {
		ArgumentNullException.ThrowIfNull(factory);
		ArgumentNullException.ThrowIfNull(onAdded);
		ArgumentNullException.ThrowIfNull(onDeactivate);
		ArgumentNullException.ThrowIfNull(onActivate);

		if (this.ActiveView is { } current
			&& !EqualityComparer<TKey>.Default.Equals(this._activeKey, key)) {
			this.ActiveView = null;
			this._activeKey = default;
			onDeactivate(current);
		}

		if (!this._cache.TryGetValue(key, out var view)) {
			view = factory();
			this._cache[key] = view;
			onAdded(view);
		}

		this._activeKey = key;
		this.ActiveView = view;
		onActivate(view);
		return view;
	}

	/// <summary>
	/// 現在アクティブな View があれば非アクティブ化します。
	/// </summary>
	/// <param name="onDeactivate">非アクティブ化を行うコールバック。</param>
	public void DeactivateCurrent(Action<TView> onDeactivate) {
		ArgumentNullException.ThrowIfNull(onDeactivate);

		if (this.ActiveView is not { } current) {
			return;
		}

		this.ActiveView = null;
		this._activeKey = default;
		onDeactivate(current);
	}

	/// <summary>
	/// アクティブな View を非アクティブ化した上で、プール内のすべてのキャッシュ済み View を削除します。
	/// </summary>
	/// <param name="onDeactivate">非アクティブ化を行うコールバック。</param>
	/// <param name="onRemove">コンテナからの削除および破棄を行うコールバック。</param>
	public void Clear(Action<TView> onDeactivate, Action<TView> onRemove) {
		ArgumentNullException.ThrowIfNull(onDeactivate);
		ArgumentNullException.ThrowIfNull(onRemove);

		this.DeactivateCurrent(onDeactivate);

		if (this._cache.Count == 0) {
			return;
		}

		var views = new List<TView>(this._cache.Values);
		this._cache.Clear();
		foreach (var view in views) {
			onRemove(view);
		}
	}
}