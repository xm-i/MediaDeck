using MediaDeck.Common.Utilities;
using Microsoft.Extensions.Caching.Distributed;

namespace MediaDeck.Core.Models.Maps;

/// <summary>
/// 地図タイルのキャッシュを包み、同じタイルの読み書きを 1 つずつ順に行うキャッシュ。
/// </summary>
/// <remarks>
/// 低いズームで世界を横に繰り返して表示すると、同じタイルが同時に読み込まれます。
/// 地図ライブラリのファイルキャッシュは書き込むファイルを占有して開くため、そのまま使うと書き込みや読み込みがぶつかって失敗します。
/// </remarks>
public sealed class KeyLockedTileCache : IDistributedCache {
	/// <summary>
	/// ロックの数。キーの数だけロックが増え続けないよう、キーのハッシュ値で固定数のロックに振り分けます。
	/// </summary>
	private const int LockCount = 64;

	private readonly IDistributedCache _inner;
	private readonly AsyncLock[] _locks = [.. Enumerable.Range(0, LockCount).Select(_ => new AsyncLock())];

	/// <summary>
	/// <see cref="KeyLockedTileCache"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="inner">実際に読み書きするキャッシュ。</param>
	public KeyLockedTileCache(IDistributedCache inner) {
		this._inner = inner;
	}

	/// <inheritdoc />
	public byte[]? Get(string key) {
		using (this.GetLock(key).Lock()) {
			return this._inner.Get(key);
		}
	}

	/// <inheritdoc />
	public async Task<byte[]?> GetAsync(string key, CancellationToken token = default) {
		using (await this.GetLock(key).LockAsync(token).ConfigureAwait(false)) {
			return await this._inner.GetAsync(key, token).ConfigureAwait(false);
		}
	}

	/// <inheritdoc />
	public void Set(string key, byte[] value, DistributedCacheEntryOptions options) {
		using (this.GetLock(key).Lock()) {
			this._inner.Set(key, value, options);
		}
	}

	/// <inheritdoc />
	public async Task SetAsync(string key, byte[] value, DistributedCacheEntryOptions options, CancellationToken token = default) {
		using (await this.GetLock(key).LockAsync(token).ConfigureAwait(false)) {
			await this._inner.SetAsync(key, value, options, token).ConfigureAwait(false);
		}
	}

	/// <inheritdoc />
	public void Refresh(string key) {
		using (this.GetLock(key).Lock()) {
			this._inner.Refresh(key);
		}
	}

	/// <inheritdoc />
	public async Task RefreshAsync(string key, CancellationToken token = default) {
		using (await this.GetLock(key).LockAsync(token).ConfigureAwait(false)) {
			await this._inner.RefreshAsync(key, token).ConfigureAwait(false);
		}
	}

	/// <inheritdoc />
	public void Remove(string key) {
		using (this.GetLock(key).Lock()) {
			this._inner.Remove(key);
		}
	}

	/// <inheritdoc />
	public async Task RemoveAsync(string key, CancellationToken token = default) {
		using (await this.GetLock(key).LockAsync(token).ConfigureAwait(false)) {
			await this._inner.RemoveAsync(key, token).ConfigureAwait(false);
		}
	}

	/// <summary>
	/// キーに対応するロックを取得します。同じキーには必ず同じロックを返します。
	/// </summary>
	/// <param name="key">キャッシュのキー。</param>
	/// <returns>キーの読み書きに使うロック。</returns>
	private AsyncLock GetLock(string key) {
		return this._locks[(uint)StringComparer.Ordinal.GetHashCode(key) % LockCount];
	}
}