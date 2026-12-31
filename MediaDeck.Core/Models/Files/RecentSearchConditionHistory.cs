using MediaDeck.Common.Base;
using MediaDeck.Composition.Interfaces.Files;
using MediaDeck.Composition.Interfaces.Tags;
using MediaDeck.Composition.Stores.State.Model;
using MediaDeck.Core.Models.CustomProperties;
using MediaDeck.Core.Models.Files.SearchConditions;
using MediaDeck.Core.Models.NotificationDispatcher;

namespace MediaDeck.Core.Models.Files;

/// <summary>
/// 検索欄で最近使った検索条件の履歴。
/// 検索欄に入力したワードと、候補から選んだ条件だけを記録する（左ペインで選んだフォルダなどは記録しない）。
/// すべてのタブで共有し、アプリを再起動しても残る。
/// </summary>
[Inject(InjectServiceLifetime.Singleton)]
public class RecentSearchConditionHistory : ModelBase {
	/// <summary>
	/// 保持する条件の最大件数。超えた分は古いものから捨てる。
	/// </summary>
	public const int MaxEntries = 20;

	private readonly ObservableList<ISearchCondition> _entries;

	/// <summary>
	/// <see cref="RecentSearchConditionHistory"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="appState">履歴を保存する、アプリ全体の状態。</param>
	/// <param name="tagsManager">タグの削除を知るためのタグマネージャー。</param>
	/// <param name="customProperties">カスタムプロパティと選択肢の削除を知るための設定。</param>
	public RecentSearchConditionHistory(AppStateModel appState, ITagsManager tagsManager, CustomPropertiesManager? customProperties = null) {
		this._entries = appState.RecentSearchConditions;

		// リネーム・削除されたアルバムと、削除されたタグ・カスタムプロパティを指す条件も書き換える
		AlbumNotifications.AlbumPathChanged
			.Subscribe(change => AlbumSearchCondition.ApplyAlbumPathChange(this._entries, change.OldPath, change.NewPath))
			.AddTo(this.CompositeDisposable);
		tagsManager.Tags.ObserveRemove()
			.Subscribe(x => TagSearchCondition.RemoveDeletedTag(this._entries, x.Value.TagId))
			.AddTo(this.CompositeDisposable);
		// 統合されたタグは、削除されたものとして取り除かれる前に、統合先のタグに付け替える
		tagsManager.TagMerged?
			.Subscribe(x => TagSearchCondition.ReplaceMergedTag(this._entries, x.Source.TagId, x.Target.TagId))
			.AddTo(this.CompositeDisposable);
		customProperties?.Definitions
			.Skip(1)
			.Subscribe(_ => CustomPropertySearchCondition.RemoveUnavailable(this._entries))
			.AddTo(this.CompositeDisposable);
	}

	/// <summary>
	/// 記録している条件を、新しい順に取得します。
	/// </summary>
	public IReadOnlyList<ISearchCondition> Entries {
		get {
			return this._entries;
		}
	}

	/// <summary>
	/// 使った条件を先頭に記録します。同じ内容の条件が既にあれば、先頭へ移します。
	/// 比較条件を設定する前のプロパティ条件などは記録しません。
	/// </summary>
	/// <param name="condition">使った条件。</param>
	public void Add(ISearchCondition condition) {
		if (condition.IsUnconfiguredStub()) {
			return;
		}
		var identity = condition.GetIdentity();
		for (var i = this._entries.Count - 1; i >= 0; i--) {
			if (this._entries[i].GetIdentity() == identity) {
				this._entries.RemoveAt(i);
			}
		}
		var entry = condition.Copy();
		if (entry is TagSearchCondition tag) {
			// 別名で一致したことは、次に出すときには関係ない
			tag.RepresentativeText = null;
		}
		this._entries.Insert(0, entry);
		while (this._entries.Count > MaxEntries) {
			this._entries.RemoveAt(this._entries.Count - 1);
		}
	}
}