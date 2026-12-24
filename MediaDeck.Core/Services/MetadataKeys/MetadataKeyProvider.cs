using System.Collections.Concurrent;
using MediaDeck.Common.Base;
using MediaDeck.Composition.Database;
using MediaDeck.Composition.Tables;
using MediaDeck.Core.Models.NotificationDispatcher;

namespace MediaDeck.Core.Services.MetadataKeys;

/// <summary>
/// データベースに保存されているメタデータ（JSON 列）のキー一覧を取得・キャッシュするサービス。
/// </summary>
[Inject(InjectServiceLifetime.Singleton, typeof(IMetadataKeyProvider))]
public class MetadataKeyProvider : ServiceBase, IMetadataKeyProvider {
	private const string UnknownTagPrefix = "Unknown tag (0x";

	private const string QuerySql = """
		SELECT json_extract(e.value, '$.Key') AS "Key", COUNT(*) AS "Count"
		FROM "MediaItems" AS m, json_each(m."Metadata", '$.Entries') AS e
		WHERE m."Metadata" IS NOT NULL AND json_extract(e.value, '$.Key') IS NOT NULL
		GROUP BY json_extract(e.value, '$.Key')
		ORDER BY "Count" DESC, "Key"
		""";

	private readonly IDbContextFactory<MediaDeckDbContext> _dbFactory;
	private readonly SemaphoreSlim _gate = new(1, 1);
	private readonly ConcurrentDictionary<string, IReadOnlyList<MetadataValueCount>> _valueCache = new(StringComparer.OrdinalIgnoreCase);
	private IReadOnlyList<MetadataKeyCount>? _cache;
	private int _version;

	/// <summary>
	/// <see cref="MetadataKeyProvider"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="dbFactory">DbContext ファクトリ。</param>
	public MetadataKeyProvider(IDbContextFactory<MediaDeckDbContext> dbFactory)
		: this(dbFactory, FileNotifications.FileRegistered, FileNotifications.FilesChanged) {
	}

	/// <summary>
	/// テスト用に通知ストリームを差し替えて <see cref="MetadataKeyProvider"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="dbFactory">DbContext ファクトリ。</param>
	/// <param name="fileRegistered">ファイル登録通知ストリーム。</param>
	/// <param name="filesChanged">ファイル変更通知ストリーム。</param>
	internal MetadataKeyProvider(
		IDbContextFactory<MediaDeckDbContext> dbFactory,
		Observable<MediaItem> fileRegistered,
		Observable<Unit> filesChanged) {
		this._dbFactory = dbFactory;

		fileRegistered
			.Subscribe(_ => this.Invalidate())
			.AddTo(this.CompositeDisposable);

		filesChanged
			.Subscribe(_ => this.Invalidate())
			.AddTo(this.CompositeDisposable);
	}

	/// <inheritdoc />
	public Task<IReadOnlyList<MetadataKeyCount>> GetKeysAsync(CancellationToken cancellationToken = default) {
		var cached = Volatile.Read(ref this._cache);
		if (cached is not null) {
			return Task.FromResult(cached);
		}

		// Microsoft.Data.Sqlite のクエリは同期実行されるため、UI スレッドを塞がないようバックグラウンドスレッドで実行する
		return Task.Run(() => this.LoadKeysCoreAsync(cancellationToken), cancellationToken);
	}

	/// <summary>
	/// 排他制御のもとでデータベースからメタデータキー一覧を読み込み、キャッシュを更新します。
	/// </summary>
	/// <param name="cancellationToken">キャンセル・トークン。</param>
	/// <returns>フィルタ済みのキーと件数の一覧。</returns>
	private async Task<IReadOnlyList<MetadataKeyCount>> LoadKeysCoreAsync(CancellationToken cancellationToken) {
		await this._gate.WaitAsync(cancellationToken).ConfigureAwait(false);
		try {
			var cached = Volatile.Read(ref this._cache);
			if (cached is not null) {
				return cached;
			}

			var versionBeforeQuery = Volatile.Read(ref this._version);

			await using var db = await this._dbFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
			var rows = await db.Database
				.SqlQueryRaw<MetadataKeyCount>(QuerySql)
				.ToListAsync(cancellationToken)
				.ConfigureAwait(false);

			var filtered = rows
				.Where(r => !string.IsNullOrWhiteSpace(r.Key)
					&& !r.Key.Contains(UnknownTagPrefix, StringComparison.Ordinal))
				.ToArray();

			// クエリ中に無効化が走った場合は古い結果をキャッシュしない
			if (Volatile.Read(ref this._version) == versionBeforeQuery) {
				Volatile.Write(ref this._cache, filtered);
			}

			return filtered;
		} finally {
			this._gate.Release();
		}
	}

	/// <inheritdoc />
	public Task<IReadOnlyList<MetadataValueCount>> GetValuesAsync(string key, CancellationToken cancellationToken = default) {
		if (string.IsNullOrWhiteSpace(key)) {
			return Task.FromResult<IReadOnlyList<MetadataValueCount>>([]);
		}

		var trimmedKey = key.Trim();
		if (this._valueCache.TryGetValue(trimmedKey, out var cached)) {
			return Task.FromResult(cached);
		}

		// Microsoft.Data.Sqlite のクエリは同期実行されるため、UI スレッドを塞がないようバックグラウンドスレッドで実行する
		return Task.Run(() => this.LoadValuesCoreAsync(trimmedKey, cancellationToken), cancellationToken);
	}

	/// <summary>
	/// 指定したメタデータキーに登録されている値の一覧をデータベースから読み込み、キャッシュを更新します。
	/// </summary>
	/// <param name="key">トリム済みのメタデータキー名。</param>
	/// <param name="cancellationToken">キャンセル・トークン。</param>
	/// <returns>フィルタ済みの値と件数の一覧。</returns>
	private async Task<IReadOnlyList<MetadataValueCount>> LoadValuesCoreAsync(string key, CancellationToken cancellationToken) {
		if (this._valueCache.TryGetValue(key, out var cached)) {
			return cached;
		}

		var versionBeforeQuery = Volatile.Read(ref this._version);

		await using var db = await this._dbFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
		var rows = await db.Database
			.SqlQuery<MetadataValueCount>($"""
				SELECT json_extract(e.value, '$.Value') AS "Value", COUNT(*) AS "Count"
				FROM "MediaItems" AS m, json_each(m."Metadata", '$.Entries') AS e
				WHERE m."Metadata" IS NOT NULL
					AND json_extract(e.value, '$.Key') = {key} COLLATE NOCASE
					AND json_extract(e.value, '$.Value') IS NOT NULL
				GROUP BY json_extract(e.value, '$.Value')
				ORDER BY "Count" DESC, "Value"
				LIMIT 200
				""")
			.ToListAsync(cancellationToken)
			.ConfigureAwait(false);

		var filtered = rows
			.Where(r => !string.IsNullOrWhiteSpace(r.Value))
			.ToArray();

		if (Volatile.Read(ref this._version) == versionBeforeQuery) {
			this._valueCache[key] = filtered;
		}

		return filtered;
	}

	/// <inheritdoc />
	public void Invalidate() {
		Interlocked.Increment(ref this._version);
		Volatile.Write(ref this._cache, null);
		this._valueCache.Clear();
	}

	/// <inheritdoc />
	protected override void Dispose(bool disposing) {
		if (disposing) {
			this._gate.Dispose();
		}
		base.Dispose(disposing);
	}
}