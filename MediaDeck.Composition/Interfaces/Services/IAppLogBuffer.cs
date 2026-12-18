using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Objects;

namespace MediaDeck.Composition.Interfaces.Services;

/// <summary>
/// 起動中のログを直近の一定件数だけメモリ上に保持するバッファ。
/// アプリ内ログコンソールやエラー件数の表示に使う。
/// </summary>
public interface IAppLogBuffer {
	/// <summary>
	/// 保持する最大件数。超えた分は古いものから捨てる。
	/// </summary>
	public int Capacity {
		get;
	}

	/// <summary>
	/// バッファ内にあるエラー以上（<see cref="AppLogLevel.Error"/> / <see cref="AppLogLevel.Fatal"/>）のログの件数
	/// </summary>
	public ReadOnlyReactiveProperty<int> ErrorCount {
		get;
	}

	/// <summary>
	/// ログが追加されたときに通知する。追加した順に、ログを追加したスレッド上で通知する。
	/// </summary>
	public Observable<AppLogEntry> EntryAdded {
		get;
	}

	/// <summary>
	/// バッファがクリアされたときに通知する。
	/// </summary>
	public Observable<Unit> Cleared {
		get;
	}

	/// <summary>
	/// ログを追加します。<see cref="AppLogEntry.Sequence"/> はバッファが割り当てます。
	/// </summary>
	/// <param name="entry">追加するログ</param>
	/// <returns>通し番号を割り当てたログ</returns>
	public AppLogEntry Add(AppLogEntry entry);

	/// <summary>
	/// 現在保持しているログを古い順に取得します。
	/// </summary>
	/// <returns>保持しているログの一覧</returns>
	public IReadOnlyList<AppLogEntry> GetSnapshot();

	/// <summary>
	/// 保持しているログをすべて破棄します。
	/// </summary>
	public void Clear();
}