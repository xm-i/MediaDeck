namespace MediaDeck.WebViewer.Media;

/// <summary>
/// ページをめくって読むファイルを開き、ページの画像を返すクラス
/// </summary>
/// <remarks>
/// 続けてめくるたびに開き直さないよう、開いたファイルをしばらく保持します。
/// 削除や移動を妨げないよう、<see cref="IdleTimeout"/> の間読まれなかったファイルは閉じます。
/// </remarks>
internal sealed class WebViewerPageReader : IDisposable {
	/// <summary>
	/// 読まれなくなってからファイルを閉じるまでの時間
	/// </summary>
	public static readonly TimeSpan IdleTimeout = TimeSpan.FromSeconds(30);

	/// <summary>
	/// 同時に開いておくファイルの数の目安。超えた場合は、読み出し中でないものを古い順に閉じる
	/// </summary>
	public const int MaxOpenSources = 4;

	private readonly Func<WebViewerMediaRecord, IWebViewerPageSource?> _sourceFactory;
	private readonly TimeProvider _timeProvider;
	private readonly ITimer _timer;
	private readonly Lock _lock = new();
	private readonly Dictionary<string, Entry> _entries = new(StringComparer.Ordinal);
	private bool _isDisposed;

	/// <summary>
	/// <see cref="WebViewerPageReader"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="sourceFactory">ファイルに応じた読み出し元を作る関数。ページをめくれない種別の場合は <c>null</c> を返す</param>
	/// <param name="timeProvider">時刻の取得元</param>
	public WebViewerPageReader(Func<WebViewerMediaRecord, IWebViewerPageSource?> sourceFactory, TimeProvider timeProvider) {
		this._sourceFactory = sourceFactory;
		this._timeProvider = timeProvider;
		this._timer = timeProvider.CreateTimer(_ => this.CloseIdleSources(), null, IdleTimeout, IdleTimeout / 2);
	}

	/// <summary>
	/// ページ数を取得します。
	/// </summary>
	/// <param name="record">メディアアイテム</param>
	/// <param name="cancellationToken">キャンセルトークン</param>
	/// <returns>ページ数。ページをめくれない種別の場合は 0</returns>
	public Task<int> GetPageCountAsync(WebViewerMediaRecord record, CancellationToken cancellationToken) {
		return this.UseSourceAsync(record, 0, source => source.GetPageCountAsync(cancellationToken));
	}

	/// <summary>
	/// ページの画像を読み出します。
	/// </summary>
	/// <param name="record">メディアアイテム</param>
	/// <param name="index">ページの位置（0 始まり）</param>
	/// <param name="cancellationToken">キャンセルトークン</param>
	/// <returns>ページの画像。その位置にページがない場合は <c>null</c></returns>
	public Task<WebViewerPageImage?> ReadPageAsync(WebViewerMediaRecord record, int index, CancellationToken cancellationToken) {
		return this.UseSourceAsync<WebViewerPageImage?>(record, null, async source => {
			var count = await source.GetPageCountAsync(cancellationToken).ConfigureAwait(false);
			return index >= 0 && index < count ? await source.ReadPageAsync(index, cancellationToken).ConfigureAwait(false) : null;
		});
	}

	/// <summary>
	/// しばらく読まれていないファイルを閉じます。
	/// </summary>
	internal void CloseIdleSources() {
		lock (this._lock) {
			var limit = this._timeProvider.GetUtcNow() - IdleTimeout;
			foreach (var (key, entry) in this._entries.Where(x => x.Value.UserCount == 0 && x.Value.LastUsedAt <= limit).ToArray()) {
				this.Close(key, entry);
			}
		}
	}

	/// <summary>
	/// 開いているファイルをすべて閉じます。読み出し中のものは、終わったときに閉じます。
	/// </summary>
	public void CloseAll() {
		lock (this._lock) {
			foreach (var (key, entry) in this._entries.ToArray()) {
				this.Close(key, entry);
			}
		}
	}

	/// <inheritdoc />
	public void Dispose() {
		this._timer.Dispose();
		lock (this._lock) {
			this._isDisposed = true;
			this.CloseAll();
		}
	}

	/// <summary>
	/// ファイルを開いて処理します。処理している間は閉じません。
	/// </summary>
	/// <typeparam name="T">結果の型</typeparam>
	/// <param name="record">メディアアイテム</param>
	/// <param name="unsupportedResult">ページをめくれない種別の場合の結果</param>
	/// <param name="action">処理</param>
	/// <returns>処理の結果</returns>
	private async Task<T> UseSourceAsync<T>(WebViewerMediaRecord record, T unsupportedResult, Func<IWebViewerPageSource, Task<T>> action) {
		if (this.Acquire(record) is not { } entry) {
			return unsupportedResult;
		}
		try {
			return await action(entry.Source).ConfigureAwait(false);
		} finally {
			this.Release(entry);
		}
	}

	/// <summary>
	/// 開いているファイルを取得します。開いていない場合は開きます。
	/// </summary>
	/// <param name="record">メディアアイテム</param>
	/// <returns>開いているファイル。ページをめくれない種別の場合は <c>null</c></returns>
	private Entry? Acquire(WebViewerMediaRecord record) {
		// ファイルが更新された場合に古い内容を返さないよう、更新日時とサイズもキーに含める
		var key = BrowserImageConverter.CreateCacheFileName(record);
		lock (this._lock) {
			ObjectDisposedException.ThrowIf(this._isDisposed, this);
			if (!this._entries.TryGetValue(key, out var entry)) {
				var source = this._sourceFactory(record);
				if (source == null) {
					return null;
				}
				var closable = this._entries.Where(x => x.Value.UserCount == 0).OrderBy(x => x.Value.LastUsedAt).Take(this._entries.Count - MaxOpenSources + 1).ToArray();
				foreach (var (oldKey, oldEntry) in closable) {
					this.Close(oldKey, oldEntry);
				}
				entry = new Entry(source);
				this._entries[key] = entry;
			}
			entry.UserCount++;
			return entry;
		}
	}

	/// <summary>
	/// 処理を終えたことを記録します。処理している間に閉じることになった場合は、ここで閉じます。
	/// </summary>
	/// <param name="entry">開いているファイル</param>
	private void Release(Entry entry) {
		lock (this._lock) {
			entry.UserCount--;
			entry.LastUsedAt = this._timeProvider.GetUtcNow();
			if (entry is { IsClosing: true, UserCount: 0 }) {
				entry.Source.Dispose();
			}
		}
	}

	/// <summary>
	/// ファイルを一覧から外して閉じます。ロックを取得した状態で呼び出します。
	/// </summary>
	/// <param name="key">キー</param>
	/// <param name="entry">開いているファイル</param>
	private void Close(string key, Entry entry) {
		this._entries.Remove(key);
		entry.IsClosing = true;
		if (entry.UserCount == 0) {
			entry.Source.Dispose();
		}
	}

	/// <summary>
	/// 開いているファイル
	/// </summary>
	/// <param name="source">ページの読み出し元</param>
	private sealed class Entry(IWebViewerPageSource source) {
		/// <summary>
		/// ページの読み出し元
		/// </summary>
		public IWebViewerPageSource Source {
			get;
		} = source;

		/// <summary>
		/// 読み出し中の処理の数
		/// </summary>
		public int UserCount {
			get;
			set;
		}

		/// <summary>
		/// 最後に読み出しを終えた日時
		/// </summary>
		public DateTimeOffset LastUsedAt {
			get;
			set;
		}

		/// <summary>
		/// 読み出しが終わり次第閉じるかどうか
		/// </summary>
		public bool IsClosing {
			get;
			set;
		}
	}
}