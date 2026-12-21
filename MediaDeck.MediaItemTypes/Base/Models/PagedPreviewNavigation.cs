using System.Collections.Generic;

namespace MediaDeck.MediaItemTypes.Base.Models;

/// <summary>
/// 詳細ビューアでページをめくれるプレビュー（アーカイブ・PDF）に共通する、ページ移動と先読み対象の計算。
/// </summary>
public static class PagedPreviewNavigation {
	/// <summary>
	/// 今のページから指定数だけ進めた（負なら戻した）ページ番号を返します。先頭・末尾で止まります。
	/// </summary>
	/// <param name="currentIndex">今のページ番号（0 始まり）。</param>
	/// <param name="delta">進める数。</param>
	/// <param name="pageCount">ページ数。</param>
	/// <returns>移動後のページ番号。ページがない場合は 0。</returns>
	public static int MovePage(int currentIndex, int delta, int pageCount) {
		if (pageCount <= 0) {
			return 0;
		}
		return Math.Clamp(currentIndex + delta, 0, pageCount - 1);
	}

	/// <summary>
	/// 1 始まりのページ番号を、0 始まりのページ位置に直します。範囲外の番号は先頭・末尾に寄せます。
	/// </summary>
	/// <param name="pageNumber">ページ番号（1 始まり）。</param>
	/// <param name="pageCount">ページ数。</param>
	/// <returns>ページ位置（0 始まり）。ページがない場合は 0。</returns>
	public static int ToPageIndex(int pageNumber, int pageCount) {
		if (pageCount <= 0) {
			return 0;
		}
		return Math.Clamp(pageNumber - 1, 0, pageCount - 1);
	}

	/// <summary>
	/// 現在のページと直近の移動方向から、進行方向優先で先読みすべきページ番号の一覧を返します。
	/// </summary>
	/// <param name="currentIndex">現在のページ番号（0 始まり）。</param>
	/// <param name="lastDelta">直近のページ移動方向（正なら進む方向、負なら戻る方向）。</param>
	/// <param name="pageCount">総ページ数。</param>
	/// <returns>先読み対象のページ番号一覧。</returns>
	public static IReadOnlyList<int> GetPrefetchPageIndices(int currentIndex, int lastDelta, int pageCount) {
		if (pageCount <= 1 || currentIndex < 0 || currentIndex >= pageCount) {
			return [];
		}

		var primaryStep = lastDelta < 0 ? -1 : 1;
		var secondaryStep = -primaryStep;
		var result = new List<int>(2);

		var primary = currentIndex + primaryStep;
		if (primary >= 0 && primary < pageCount) {
			result.Add(primary);
		}

		var secondary = currentIndex + secondaryStep;
		if (secondary >= 0 && secondary < pageCount) {
			result.Add(secondary);
		}

		return result;
	}
}