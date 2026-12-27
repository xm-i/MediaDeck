using MediaDeck.Common.Base;
using MediaDeck.Composition.Interfaces.Files;
using MediaDeck.Composition.Interfaces.Notifications;
using MediaDeck.Composition.Interfaces.Tags;
using MediaDeck.Core.Models.Files.SearchConditions;
using MediaDeck.Core.Models.NotificationDispatcher;

namespace MediaDeck.Core.Models.Files;

/// <summary>
/// タブごとの「戻る・進む」の履歴。
/// 利用者の操作で検索条件（フォルダ・アルバム・タグ・ワード・プロパティなど）が変わるたびに、その時点の条件を 1 件積む。
/// 並べ替え・グループ・フィルター・表示形式は「どう見るか」の設定なので履歴に含めない。
/// 履歴はメモリ上だけで持ち、アプリを再起動すると消える。
/// </summary>
[Inject(InjectServiceLifetime.Scoped)]
public class SearchNavigationHistory : ModelBase {
	/// <summary>
	/// 保持する履歴の最大件数。超えた分は古いものから捨てる。
	/// </summary>
	public const int MaxEntries = 50;

	private readonly SearchConditionManager _searchConditionManager;
	private readonly ISearchConditionNotificationDispatcher _dispatcher;
	private readonly List<SearchNavigationEntry> _entries = [];
	private readonly ReactiveProperty<bool> _canGoBack = new(false);
	private readonly ReactiveProperty<bool> _canGoForward = new(false);
	private readonly Subject<long?> _navigated = new();

	/// <summary>現在の位置（<see cref="_entries"/> のインデックス）</summary>
	private int _currentIndex;

	/// <summary>
	/// <see cref="SearchNavigationHistory"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="searchConditionManager">このタブの検索条件マネージャー。</param>
	/// <param name="dispatcher">このタブの検索条件通知ディスパッチャ。</param>
	/// <param name="tagsManager">タグの削除を知るためのタグマネージャー。</param>
	public SearchNavigationHistory(SearchConditionManager searchConditionManager, ISearchConditionNotificationDispatcher dispatcher, ITagsManager tagsManager) {
		this._searchConditionManager = searchConditionManager;
		this._dispatcher = dispatcher;
		this._canGoBack.AddTo(this.CompositeDisposable);
		this._canGoForward.AddTo(this.CompositeDisposable);
		this._navigated.AddTo(this.CompositeDisposable);

		// 起動時（タブの読み込み時）の条件を最初の 1 件にする
		this._entries.Add(new SearchNavigationEntry([.. searchConditionManager.SearchConditions]));

		searchConditionManager.Committed
			.Subscribe(_ => this.Record())
			.AddTo(this.CompositeDisposable);
		searchConditionManager.Rewritten
			.Subscribe(_ => this.ReplaceCurrentConditions())
			.AddTo(this.CompositeDisposable);
		// リネーム・削除されたアルバムを指す履歴も書き換える（現在の条件は AlbumRepository が書き換える）
		AlbumNotifications.AlbumPathChanged
			.Subscribe(change => this.RewriteEntries(conditions => AlbumSearchCondition.ApplyAlbumPathChange(conditions, change.OldPath, change.NewPath)))
			.AddTo(this.CompositeDisposable);
		// 削除されたタグを指す履歴も書き換える（現在の条件は SearchConditionManager が書き換える）
		tagsManager.Tags.ObserveRemove()
			.Subscribe(x => this.RewriteEntries(conditions => TagSearchCondition.RemoveDeletedTag(conditions, x.Value.TagId)))
			.AddTo(this.CompositeDisposable);
	}

	/// <summary>
	/// 戻れるかどうかを取得します。
	/// </summary>
	public ReadOnlyReactiveProperty<bool> CanGoBack {
		get {
			return this._canGoBack;
		}
	}

	/// <summary>
	/// 進めるかどうかを取得します。
	/// </summary>
	public ReadOnlyReactiveProperty<bool> CanGoForward {
		get {
			return this._canGoForward;
		}
	}

	/// <summary>
	/// 戻る・進むで検索条件を復元したときに、その履歴で選択していたメディアアイテムの ID（なければ <c>null</c>）を通知します。
	/// </summary>
	public Observable<long?> Navigated {
		get {
			return this._navigated;
		}
	}

	/// <summary>
	/// 履歴の件数を取得します。
	/// </summary>
	public int Count {
		get {
			return this._entries.Count;
		}
	}

	/// <summary>
	/// 現在の位置を取得します（0 が最も古い履歴）。
	/// </summary>
	public int CurrentIndex {
		get {
			return this._currentIndex;
		}
	}

	/// <summary>
	/// 1 つ前の検索条件に戻します。戻れない場合は何もしません。
	/// </summary>
	public void GoBack() {
		if (this._currentIndex > 0) {
			this.NavigateTo(this._currentIndex - 1);
		}
	}

	/// <summary>
	/// 1 つ先の検索条件に進めます。進めない場合は何もしません。
	/// </summary>
	public void GoForward() {
		if (this._currentIndex < this._entries.Count - 1) {
			this.NavigateTo(this._currentIndex + 1);
		}
	}

	/// <summary>
	/// 現在の履歴で選択しているメディアアイテムを記録します。戻る・進むでこの履歴に戻ったときに選択し直すために使います。
	/// </summary>
	/// <param name="mediaItemId">選択しているメディアアイテムの ID。選択していない場合は <c>null</c>。</param>
	public void UpdateCurrentSelection(long? mediaItemId) {
		this._entries[this._currentIndex].SelectedMediaItemId = mediaItemId;
	}

	/// <summary>
	/// 指定した位置の履歴の検索条件を復元します。
	/// </summary>
	/// <param name="index">移動先の位置。</param>
	private void NavigateTo(int index) {
		this._currentIndex = index;
		var entry = this._entries[index];
		this.UpdateCanNavigate();
		// 履歴に積まない書き換えとして復元する（Rewritten で現在の履歴が同じ内容に置き換わるだけ）
		this._dispatcher.RewriteRequest.OnNext(conditions => {
			conditions.Clear();
			conditions.AddRange(entry.Conditions);
		});
		this._navigated.OnNext(entry.SelectedMediaItemId);
	}

	/// <summary>
	/// 利用者の操作で変わった検索条件を履歴に積みます。
	/// 前と同じ条件や、入力途中のプロパティ条件を含む場合は積みません。
	/// </summary>
	private void Record() {
		var conditions = this._searchConditionManager.SearchConditions.ToArray();
		if (conditions.Any(IsIncompleteCondition) || AreSame(conditions, this._entries[this._currentIndex].Conditions)) {
			return;
		}
		// 戻ったあとに別の操作をしたら、その先の履歴は捨てる（ブラウザと同じ）
		this._entries.RemoveRange(this._currentIndex + 1, this._entries.Count - this._currentIndex - 1);
		this._entries.Add(new SearchNavigationEntry(conditions));
		if (this._entries.Count > MaxEntries) {
			this._entries.RemoveRange(0, this._entries.Count - MaxEntries);
		}
		this._currentIndex = this._entries.Count - 1;
		this.UpdateCanNavigate();
	}

	/// <summary>
	/// 自動書き換えのあとの検索条件で、現在の履歴の条件を置き換えます（選択していたアイテムはそのまま）。
	/// </summary>
	private void ReplaceCurrentConditions() {
		this._entries[this._currentIndex].Conditions = [.. this._searchConditionManager.SearchConditions];
		this.RemoveAdjacentDuplicates();
	}

	/// <summary>
	/// すべての履歴の検索条件に書き換えを適用します。
	/// </summary>
	/// <param name="rewrite">条件リストを書き換える処理。</param>
	private void RewriteEntries(Action<IList<ISearchCondition>> rewrite) {
		foreach (var entry in this._entries) {
			var conditions = entry.Conditions.ToList();
			rewrite(conditions);
			entry.Conditions = [.. conditions];
		}
		this.RemoveAdjacentDuplicates();
	}

	/// <summary>
	/// 書き換えで同じ条件になった隣り合う履歴を 1 件にまとめます。
	/// </summary>
	private void RemoveAdjacentDuplicates() {
		for (var i = this._entries.Count - 1; i > 0; i--) {
			if (!AreSame(this._entries[i].Conditions, this._entries[i - 1].Conditions)) {
				continue;
			}
			// 現在の位置の履歴は残す（選択していたアイテムの記録を失わないため）
			var removeIndex = i == this._currentIndex ? i - 1 : i;
			this._entries.RemoveAt(removeIndex);
			if (removeIndex < this._currentIndex) {
				this._currentIndex--;
			}
		}
		this.UpdateCanNavigate();
	}

	/// <summary>
	/// 戻れるかどうか・進めるかどうかを更新します。
	/// </summary>
	private void UpdateCanNavigate() {
		this._canGoBack.Value = this._currentIndex > 0;
		this._canGoForward.Value = this._currentIndex < this._entries.Count - 1;
	}

	/// <summary>
	/// 入力途中（比較条件を設定する前）のプロパティ条件またはメタデータ条件かどうかを判定します。
	/// </summary>
	/// <param name="condition">判定する検索条件。</param>
	/// <returns>入力途中の場合は <c>true</c>。</returns>
	private static bool IsIncompleteCondition(ISearchCondition condition) {
		return condition is PropertySearchCondition { IsConfigured: false } or MetadataSearchCondition { IsConfigured: false };
	}

	/// <summary>
	/// 2 つの検索条件の並びが同じ内容かどうかを判定します。
	/// </summary>
	/// <param name="left">比較する条件の並び。</param>
	/// <param name="right">比較する条件の並び。</param>
	/// <returns>同じ内容の場合は <c>true</c>。</returns>
	private static bool AreSame(ISearchCondition[] left, ISearchCondition[] right) {
		return left.Length == right.Length && left.Select(GetIdentity).SequenceEqual(right.Select(GetIdentity));
	}

	/// <summary>
	/// 検索条件の内容を表す文字列を取得します。
	/// </summary>
	/// <remarks>
	/// タグ条件の表示文字列には、サジェストで一致した別名やタグの現在の名前が入って変わることがあるため、タグ ID で比べる。
	/// </remarks>
	/// <param name="condition">検索条件。</param>
	/// <returns>条件の種類と内容を表す文字列。</returns>
	private static string GetIdentity(ISearchCondition condition) {
		return condition switch {
			TagSearchCondition tag => $"tag:{tag.TagId}{(tag.IsExcluded ? ":not" : string.Empty)}",
			_ => $"{condition.GetType().FullName}:{condition.DisplayText}"
		};
	}

	/// <summary>
	/// 履歴 1 件分の内容。
	/// </summary>
	/// <param name="conditions">検索条件。</param>
	private sealed class SearchNavigationEntry(ISearchCondition[] conditions) {
		/// <summary>
		/// 検索条件を取得または設定します。
		/// </summary>
		public ISearchCondition[] Conditions {
			get;
			set;
		} = conditions;

		/// <summary>
		/// この履歴で最後に選択していたメディアアイテムの ID を取得または設定します。
		/// </summary>
		public long? SelectedMediaItemId {
			get;
			set;
		}
	}
}