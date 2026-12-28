using MediaDeck.Composition.Interfaces.MediaItemTypes.Models;

namespace MediaDeck.Core.Models.Files;

/// <summary>
/// 選択中のファイルのお気に入りの集計結果。
/// </summary>
/// <param name="FavoriteCount">お気に入りのファイルの件数</param>
/// <param name="TotalCount">すべてのファイルの件数</param>
public readonly record struct MediaItemFavoriteSummary(int FavoriteCount, int TotalCount) {
	/// <summary>
	/// すべてのファイルがお気に入りかどうか（ファイルが無い場合は <c>false</c>）
	/// </summary>
	public bool IsAll {
		get {
			return this.TotalCount > 0 && this.FavoriteCount == this.TotalCount;
		}
	}

	/// <summary>
	/// お気に入りのファイルと、そうでないファイルが混ざっているかどうか
	/// </summary>
	public bool IsMixed {
		get {
			return this.FavoriteCount > 0 && this.FavoriteCount < this.TotalCount;
		}
	}

	/// <summary>
	/// ファイルのお気に入りを集計します。
	/// </summary>
	/// <param name="files">対象ファイル群</param>
	/// <returns>集計結果</returns>
	public static MediaItemFavoriteSummary Create(IReadOnlyCollection<IMediaItemModel> files) {
		ArgumentNullException.ThrowIfNull(files);
		return new(files.Count(x => x.IsFavorite), files.Count);
	}
}