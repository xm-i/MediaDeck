using MediaDeck.Core.Models.Maps;
using Microsoft.Extensions.Caching.Distributed;
using Moq;
using Shouldly;

namespace MediaDeck.Core.Tests.Models.Maps;

/// <summary>
/// <see cref="KeyLockedTileCache"/> の単体テスト。
/// </summary>
public class KeyLockedTileCacheTests {
	private const string Key = "OpenStreetMap/0/0/0.png";

	/// <summary>
	/// 同じタイルの書き込みと読み込みが重なっても、1 つずつ順に行うことを検証します。
	/// </summary>
	[Fact]
	public async Task SameKey_RunsOneAtATime() {
		var inner = new BlockingCache();
		var cache = new KeyLockedTileCache(inner);

		var tasks = new[] {
			cache.SetAsync(Key, [1], new DistributedCacheEntryOptions()),
			cache.SetAsync(Key, [1], new DistributedCacheEntryOptions()),
			cache.GetAsync(Key),
			cache.RemoveAsync(Key),
		};

		inner.StartedKeys.Count.ShouldBe(1);

		inner.Release.SetResult();
		await Task.WhenAll(tasks).WaitAsync(TestTimeouts.Wait);

		inner.StartedKeys.Count.ShouldBe(4);
		inner.MaxConcurrency.ShouldBe(1);
	}

	/// <summary>
	/// あるタイルの書き込みが終わらなくても、ほかのタイルの読み込みは待たされないことを検証します。
	/// </summary>
	[Fact]
	public async Task DifferentKeys_DoNotWaitForEachOther() {
		var inner = new BlockingCache();
		var cache = new KeyLockedTileCache(inner);

		// ロックの数は決まっていて、別のタイルが同じロックになることもあるため、多くのタイルで確かめる
		var tasks = Enumerable.Range(0, 200)
			.Select(x => cache.SetAsync($"OpenStreetMap/10/{x}/0.png", [1], new DistributedCacheEntryOptions()))
			.ToArray();

		inner.StartedKeys.Count.ShouldBeGreaterThan(1);

		inner.Release.SetResult();
		await Task.WhenAll(tasks).WaitAsync(TestTimeouts.Wait);

		inner.StartedKeys.Count.ShouldBe(200);
	}

	/// <summary>
	/// 読み書きに失敗したあとも、同じタイルを続けて読み書きできることを検証します。
	/// </summary>
	[Fact]
	public async Task SameKey_CanBeUsedAfterFailure() {
		var inner = new BlockingCache { Failure = new IOException("書き込み失敗") };
		inner.Release.SetResult();
		var cache = new KeyLockedTileCache(inner);

		await Should.ThrowAsync<IOException>(() => cache.SetAsync(Key, [1], new DistributedCacheEntryOptions()));
		Should.Throw<IOException>(() => cache.Set(Key, [1], new DistributedCacheEntryOptions()));

		inner.Failure = null;
		(await cache.GetAsync(Key).WaitAsync(TestTimeouts.Wait)).ShouldBe(BlockingCache.Value);
		cache.Get(Key).ShouldBe(BlockingCache.Value);
	}

	/// <summary>
	/// 渡した値をそのまま元のキャッシュへ書き込み、読み込んだ値をそのまま返すことを検証します。
	/// </summary>
	[Fact]
	public async Task PassesValuesThrough() {
		var inner = new Mock<IDistributedCache>();
		var options = new DistributedCacheEntryOptions { AbsoluteExpirationRelativeToNow = TimeSpan.FromDays(7) };
		byte[] value = [1, 2, 3];
		inner.Setup(x => x.Get(Key)).Returns(value);
		inner.Setup(x => x.GetAsync(Key, CancellationToken.None)).ReturnsAsync(value);
		var cache = new KeyLockedTileCache(inner.Object);

		cache.Get(Key).ShouldBeSameAs(value);
		(await cache.GetAsync(Key)).ShouldBeSameAs(value);
		cache.Set(Key, value, options);
		await cache.SetAsync(Key, value, options);
		cache.Refresh(Key);
		await cache.RefreshAsync(Key);
		cache.Remove(Key);
		await cache.RemoveAsync(Key);

		inner.Verify(x => x.Set(Key, value, options), Times.Once);
		inner.Verify(x => x.SetAsync(Key, value, options, CancellationToken.None), Times.Once);
		inner.Verify(x => x.Refresh(Key), Times.Once);
		inner.Verify(x => x.RefreshAsync(Key, CancellationToken.None), Times.Once);
		inner.Verify(x => x.Remove(Key), Times.Once);
		inner.Verify(x => x.RemoveAsync(Key, CancellationToken.None), Times.Once);
	}

	/// <summary>
	/// <see cref="Release"/> が完了するまで非同期の読み書きを終えず、同時に動いた数を数えるキャッシュ。
	/// </summary>
	private sealed class BlockingCache : IDistributedCache {
		/// <summary>
		/// 読み込みで返す値。
		/// </summary>
		public static readonly byte[] Value = [1, 2, 3];

		private readonly Lock _lock = new();
		private int _running;

		/// <summary>
		/// 非同期の読み書きを終えてよくなったことを知らせます。
		/// </summary>
		public TaskCompletionSource Release {
			get;
		} = new(TaskCreationOptions.RunContinuationsAsynchronously);

		/// <summary>
		/// 読み書きを始めたキーの一覧を取得します。
		/// </summary>
		public List<string> StartedKeys {
			get;
		} = [];

		/// <summary>
		/// 同時に動いた数の最大を取得します。
		/// </summary>
		public int MaxConcurrency {
			get;
			private set;
		}

		/// <summary>
		/// 読み書きで起こす例外を取得または設定します。<c>null</c> なら成功します。
		/// </summary>
		public Exception? Failure {
			get;
			set;
		}

		/// <inheritdoc />
		public byte[]? Get(string key) {
			this.ThrowIfFailure();
			return Value;
		}

		/// <inheritdoc />
		public async Task<byte[]?> GetAsync(string key, CancellationToken token = default) {
			await this.RunAsync(key);
			return Value;
		}

		/// <inheritdoc />
		public void Set(string key, byte[] value, DistributedCacheEntryOptions options) {
			this.ThrowIfFailure();
		}

		/// <inheritdoc />
		public Task SetAsync(string key, byte[] value, DistributedCacheEntryOptions options, CancellationToken token = default) {
			return this.RunAsync(key);
		}

		/// <inheritdoc />
		public void Refresh(string key) {
			this.ThrowIfFailure();
		}

		/// <inheritdoc />
		public Task RefreshAsync(string key, CancellationToken token = default) {
			return this.RunAsync(key);
		}

		/// <inheritdoc />
		public void Remove(string key) {
			this.ThrowIfFailure();
		}

		/// <inheritdoc />
		public Task RemoveAsync(string key, CancellationToken token = default) {
			return this.RunAsync(key);
		}

		private async Task RunAsync(string key) {
			lock (this._lock) {
				this.StartedKeys.Add(key);
				this._running++;
				this.MaxConcurrency = Math.Max(this.MaxConcurrency, this._running);
			}
			try {
				await this.Release.Task;
				this.ThrowIfFailure();
			} finally {
				lock (this._lock) {
					this._running--;
				}
			}
		}

		private void ThrowIfFailure() {
			if (this.Failure is { } failure) {
				throw failure;
			}
		}
	}
}