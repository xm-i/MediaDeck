using MediaDeck.Common.Base;
using MediaDeck.Composition.Database;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces.Files;
using MediaDeck.Composition.Interfaces.Notifications;
using MediaDeck.Composition.Stores.State.Model;
using MediaDeck.Composition.Tables;
using MediaDeck.Core.Models.Files.SearchConditions;
using MediaDeck.Core.Services.FileChangeMonitor;

namespace MediaDeck.Core.Models.Files.Filter;

/// <summary>
/// タブごとに、フォルダグループ配下のファイルを検索結果に表示するかどうかを管理するモデル。
/// 既定では配下のファイルはフォルダグループ自体にまとめて表示し、検索結果には出さない。
/// </summary>
[Inject(InjectServiceLifetime.Scoped)]
public class FolderGroupContentsSelector : ModelBase {
	/// <summary>
	/// <see cref="FolderGroupContentsSelector"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="tabState">タブ状態モデル。</param>
	/// <param name="dispatcher">検索条件変更通知ディスパッチャー。</param>
	public FolderGroupContentsSelector(TabStateModel tabState, ISearchConditionNotificationDispatcher dispatcher) {
		this.ShowFolderGroupContents = tabState.SearchState.ShowFolderGroupContents;
		this.ShowFolderGroupContents
			.Skip(1)
			.Subscribe(_ => dispatcher.FilterChanged.OnNext(Unit.Default))
			.AddTo(this.CompositeDisposable);
	}

	/// <summary>
	/// フォルダグループ配下のファイルも検索結果に表示するかどうかを取得します。
	/// </summary>
	public ReactiveProperty<bool> ShowFolderGroupContents {
		get;
	}

	/// <summary>
	/// 指定された検索条件で、フォルダグループ配下のファイルを検索結果から除外するかどうかを判定します。
	/// 次のいずれかに当てはまる場合は除外しません。
	/// <list type="bullet">
	/// <item>配下のファイルも表示する設定になっている</item>
	/// <item>アルバムで検索している（アルバムのファイルは利用者が明示的に入れたものなので、すべて表示する）</item>
	/// <item>フォルダグループ自体、またはその中のフォルダで検索している（フォルダグループを開いた状態）</item>
	/// </list>
	/// </summary>
	/// <param name="db">DBコンテキスト</param>
	/// <param name="searchConditions">検索条件</param>
	/// <param name="cancellationToken">キャンセルトークン</param>
	/// <returns>除外する場合は <c>true</c></returns>
	public async Task<bool> ShouldHideContentsAsync(MediaDeckDbContext db, IEnumerable<ISearchCondition> searchConditions, CancellationToken cancellationToken = default) {
		if (this.ShowFolderGroupContents.Value) {
			return false;
		}

		var conditions = searchConditions.ToArray();
		if (conditions.Any(x => x is AlbumSearchCondition)) {
			return false;
		}

		var folderPaths = conditions
			.OfType<IFolderSearchCondition>()
			.Select(x => x.FolderPath)
			.ToArray();
		if (folderPaths.Length == 0) {
			return true;
		}

		var folderGroupPaths = await db.MediaItems
			.AsNoTracking()
			.Where(x => x.MediaType == MediaType.FolderGroup)
			.Select(x => x.FilePath)
			.ToListAsync(cancellationToken)
			.ConfigureAwait(false);

		return !folderPaths.Any(folderPath => folderGroupPaths.Any(groupPath => FileChangePathUtility.IsSelfOrDescendant(folderPath, groupPath)));
	}

	/// <summary>
	/// フォルダグループ配下のファイルを除外する条件をクエリに適用します。
	/// </summary>
	/// <param name="query">対象のクエリ</param>
	/// <returns>条件適用後のクエリ</returns>
	public static IQueryable<MediaItem> ExcludeContents(IQueryable<MediaItem> query) {
		return query.Where(x => !x.IsUnderFolderGroup);
	}
}