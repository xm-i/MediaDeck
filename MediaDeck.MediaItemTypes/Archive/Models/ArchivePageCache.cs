using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;

namespace MediaDeck.MediaItemTypes.Archive.Models;

/// <summary>
/// アーカイブのページ画像バイト列をページ番号ごとに保持するスレッドセーフな LRU キャッシュ。
/// </summary>
public sealed class ArchivePageCache {
	/// <summary>
	/// 既定の最大保持ページ数。
	/// </summary>
	public const int DefaultMaxEntries = 7;

	/// <summary>
	/// 既定の最大合計バイト数（64 MB）。
	/// </summary>
	public const long DefaultMaxTotalBytes = 64L * 1024 * 1024;

	private readonly object _syncRoot = new();
	private readonly int _maxEntries;
	private readonly long _maxTotalBytes;
	private readonly Dictionary<int, LinkedListNode<CacheEntry>> _map = [];
	private readonly LinkedList<CacheEntry> _lruList = [];

	/// <summary>
	/// キャッシュの 1 件。
	/// </summary>
	/// <param name="PageIndex">ページ番号（0 始まり）。</param>
	/// <param name="Bytes">ページ画像のバイト列。</param>
	/// <param name="IsConverted">表示用に変換した後の内容かどうか。</param>
	private sealed record CacheEntry(int PageIndex, byte[] Bytes, bool IsConverted);

	/// <summary>
	/// <see cref="ArchivePageCache"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="maxEntries">最大保持ページ数（1 以上）。</param>
	/// <param name="maxTotalBytes">最大合計バイト数（1 以上）。</param>
	public ArchivePageCache(int maxEntries = DefaultMaxEntries, long maxTotalBytes = DefaultMaxTotalBytes) {
		ArgumentOutOfRangeException.ThrowIfLessThan(maxEntries, 1);
		ArgumentOutOfRangeException.ThrowIfLessThan(maxTotalBytes, 1L);
		this._maxEntries = maxEntries;
		this._maxTotalBytes = maxTotalBytes;
	}

	/// <summary>
	/// 現在キャッシュされているページ数を取得します。
	/// </summary>
	public int Count {
		get {
			lock (this._syncRoot) {
				return this._map.Count;
			}
		}
	}

	/// <summary>
	/// 現在キャッシュされている合計バイト数を取得します。
	/// </summary>
	public long TotalBytes {
		get;
		private set;
	}

	/// <summary>
	/// 指定されたページ番号のバイト列をキャッシュから取得します。ヒットした場合は LRU の先頭へ移動します。
	/// </summary>
	/// <param name="pageIndex">ページ番号（0 始まり）。</param>
	/// <param name="bytes">取得されたバイト列。</param>
	/// <returns>キャッシュに存在した場合は <c>true</c>。</returns>
	public bool TryGet(int pageIndex, [NotNullWhen(true)] out byte[]? bytes) {
		lock (this._syncRoot) {
			if (!this._map.TryGetValue(pageIndex, out var node)) {
				bytes = null;
				return false;
			}

			this._lruList.Remove(node);
			this._lruList.AddFirst(node);
			bytes = node.Value.Bytes;
			return true;
		}
	}

	/// <summary>
	/// 指定されたページ番号の、アーカイブに入っているままのバイト列を取得します。ヒットした場合は LRU の先頭へ移動します。
	/// </summary>
	/// <param name="pageIndex">ページ番号（0 始まり）。</param>
	/// <param name="bytes">取得されたバイト列。</param>
	/// <returns>キャッシュに存在した場合は <c>true</c>。表示用に変換した後の内容だけがある場合は <c>false</c>。</returns>
	public bool TryGetOriginal(int pageIndex, [NotNullWhen(true)] out byte[]? bytes) {
		lock (this._syncRoot) {
			if (!this._map.TryGetValue(pageIndex, out var node) || node.Value.IsConverted) {
				bytes = null;
				return false;
			}
			return this.TryGet(pageIndex, out bytes);
		}
	}

	/// <summary>
	/// 指定されたページ番号がキャッシュに含まれているかどうかを、LRU 順序を変更せずに確認します。
	/// </summary>
	/// <param name="pageIndex">ページ番号（0 始まり）。</param>
	/// <returns>キャッシュに含まれている場合は <c>true</c>。</returns>
	public bool Contains(int pageIndex) {
		lock (this._syncRoot) {
			return this._map.ContainsKey(pageIndex);
		}
	}

	/// <summary>
	/// 指定されたページ番号のバイト列をキャッシュに登録（または更新）します。
	/// 単体で最大合計バイト数を超える場合は登録せず、既存エントリがあれば削除します。
	/// </summary>
	/// <param name="pageIndex">ページ番号（0 始まり）。</param>
	/// <param name="bytes">ページ画像のバイト列。</param>
	/// <param name="isConverted">アーカイブに入っている内容ではなく、表示用に変換した後の内容かどうか。</param>
	public void Set(int pageIndex, byte[] bytes, bool isConverted = false) {
		ArgumentNullException.ThrowIfNull(bytes);

		lock (this._syncRoot) {
			if (this._map.TryGetValue(pageIndex, out var existingNode)) {
				this._lruList.Remove(existingNode);
				this._map.Remove(pageIndex);
				this.TotalBytes -= existingNode.Value.Bytes.Length;
			}

			if (bytes.Length > this._maxTotalBytes) {
				return;
			}

			var entry = new CacheEntry(pageIndex, bytes, isConverted);
			var newNode = new LinkedListNode<CacheEntry>(entry);
			this._lruList.AddFirst(newNode);
			this._map[pageIndex] = newNode;
			this.TotalBytes += bytes.Length;

			while (this._map.Count > this._maxEntries || this.TotalBytes > this._maxTotalBytes) {
				var tail = this._lruList.Last;
				if (tail == null) {
					break;
				}
				this._lruList.RemoveLast();
				this._map.Remove(tail.Value.PageIndex);
				this.TotalBytes -= tail.Value.Bytes.Length;
			}
		}
	}

	/// <summary>
	/// キャッシュ内のすべてのエントリを削除します。
	/// </summary>
	public void Clear() {
		lock (this._syncRoot) {
			this._map.Clear();
			this._lruList.Clear();
			this.TotalBytes = 0;
		}
	}
}