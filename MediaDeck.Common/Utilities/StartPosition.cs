namespace MediaDeck.Common.Utilities;

/// <summary>
/// ファイルを途中から開くときの開始位置を表します。
/// 動画では再生位置（<see cref="Time"/>）、PDF ではページ番号（<see cref="Page"/>）、
/// アーカイブではエントリ名（<see cref="Entry"/>）またはページ番号を使います。
/// </summary>
public readonly record struct StartPosition {
	/// <summary>
	/// 再生の開始位置。動画以外では <c>null</c>。
	/// </summary>
	public TimeSpan? Time {
		get;
		init;
	}

	/// <summary>
	/// 開始ページの番号（1 始まり）。ページで表せない場合は <c>null</c>。
	/// </summary>
	public int? Page {
		get;
		init;
	}

	/// <summary>
	/// アーカイブの中の開始エントリ名。アーカイブ以外では <c>null</c>。
	/// 外部プログラムに渡すときは、アーカイブを開いてページ番号に直します。
	/// </summary>
	public string? Entry {
		get;
		init;
	}

	/// <summary>
	/// 再生の開始位置を表す <see cref="StartPosition"/> を作ります。
	/// </summary>
	/// <param name="time">再生の開始位置。</param>
	/// <returns>開始位置。</returns>
	public static StartPosition FromTime(TimeSpan time) {
		return new() {
			Time = time
		};
	}

	/// <summary>
	/// 開始ページを表す <see cref="StartPosition"/> を作ります。
	/// </summary>
	/// <param name="page">開始ページの番号（1 始まり）。</param>
	/// <returns>開始位置。</returns>
	public static StartPosition FromPage(int page) {
		return new() {
			Page = page
		};
	}

	/// <summary>
	/// アーカイブの中の開始エントリを表す <see cref="StartPosition"/> を作ります。
	/// </summary>
	/// <param name="entry">アーカイブの中のエントリ名。</param>
	/// <returns>開始位置。</returns>
	public static StartPosition FromEntry(string entry) {
		return new() {
			Entry = entry
		};
	}
}