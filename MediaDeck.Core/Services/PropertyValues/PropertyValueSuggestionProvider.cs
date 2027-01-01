using System.Collections.Concurrent;
using MediaDeck.Common.Base;
using MediaDeck.Common.Utilities;
using MediaDeck.Composition.Database;
using MediaDeck.Composition.Objects;
using MediaDeck.Composition.Tables;
using MediaDeck.Core.Models.NotificationDispatcher;

namespace MediaDeck.Core.Services.PropertyValues;

/// <summary>
/// データベースに保存されている <c>prop.</c> 検索用の文字列値候補を取得・キャッシュするサービス。
/// </summary>
[Inject(InjectServiceLifetime.Singleton, typeof(IPropertyValueSuggestionProvider))]
public class PropertyValueSuggestionProvider : ServiceBase, IPropertyValueSuggestionProvider {
	/// <summary>
	/// フィルタ未指定時にキャッシュへ保持する最大候補件数。
	/// </summary>
	public const int InitialCacheLimit = 200;

	/// <summary>
	/// 英字の大文字と小文字を区別しない SQLite の照合順序。
	/// </summary>
	private const string NoCaseCollation = "NOCASE";

	private static readonly HashSet<string> SupportedMediaItemProperties = new(StringComparer.OrdinalIgnoreCase) {
		nameof(MediaItem.Description),
		nameof(MediaItem.DirectoryPath),
		nameof(MediaItem.FilePath),
		nameof(MediaItem.CameraMake),
		nameof(MediaItem.CameraModel),
		nameof(MediaItem.LensModel),
	};

	private readonly IDbContextFactory<MediaDeckDbContext> _dbFactory;
	private readonly ConcurrentDictionary<string, PropertyValueSuggestionResult> _mediaItemCache = new(StringComparer.OrdinalIgnoreCase);
	private readonly ConcurrentDictionary<int, PropertyValueSuggestionResult> _customPropertyCache = new();
	private int _mediaItemVersion;
	private int _customPropertyVersion;

	/// <summary>
	/// <see cref="PropertyValueSuggestionProvider"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="dbFactory">DbContext ファクトリ。</param>
	public PropertyValueSuggestionProvider(IDbContextFactory<MediaDeckDbContext> dbFactory)
		: this(
			dbFactory,
			FileNotifications.FileRegistered,
			FileNotifications.FilesChanged,
			FileNotifications.FileReanalyzed,
			FileNotifications.ReanalysisBatchCompleted,
			FileNotifications.DescriptionUpdated,
			FileNotifications.CustomPropertiesUpdated) {
	}

	/// <summary>
	/// テスト用に通知ストリームを差し替えて <see cref="PropertyValueSuggestionProvider"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="dbFactory">DbContext ファクトリ。</param>
	/// <param name="fileRegistered">ファイル登録通知ストリーム。</param>
	/// <param name="filesChanged">ファイル変更通知ストリーム。</param>
	/// <param name="fileReanalyzed">ファイル再解析通知ストリーム。</param>
	/// <param name="reanalysisBatchCompleted">一括再解析完了通知ストリーム。</param>
	/// <param name="descriptionUpdated">説明文更新通知ストリーム。</param>
	/// <param name="customPropertiesUpdated">カスタムプロパティ更新通知ストリーム。</param>
	internal PropertyValueSuggestionProvider(
		IDbContextFactory<MediaDeckDbContext> dbFactory,
		Observable<MediaItem> fileRegistered,
		Observable<Unit> filesChanged,
		Observable<MediaItem> fileReanalyzed,
		Observable<Unit> reanalysisBatchCompleted,
		Observable<Unit> descriptionUpdated,
		Observable<IReadOnlyDictionary<long, CustomPropertyValueSet>> customPropertiesUpdated) {
		this._dbFactory = dbFactory;

		fileRegistered
			.Subscribe(_ => this.InvalidateMediaItemCache())
			.AddTo(this.CompositeDisposable);

		fileReanalyzed
			.Subscribe(_ => this.InvalidateMediaItemCache())
			.AddTo(this.CompositeDisposable);

		reanalysisBatchCompleted
			.Subscribe(_ => this.InvalidateMediaItemCache())
			.AddTo(this.CompositeDisposable);

		descriptionUpdated
			.Subscribe(_ => this.InvalidateMediaItemCache())
			.AddTo(this.CompositeDisposable);

		customPropertiesUpdated
			.Subscribe(_ => this.InvalidateCustomPropertyCache())
			.AddTo(this.CompositeDisposable);

		filesChanged
			.Subscribe(_ => this.Invalidate())
			.AddTo(this.CompositeDisposable);
	}

	/// <inheritdoc />
	public Task<PropertyValueSuggestionResult> GetMediaItemPropertyValuesAsync(
		string propertyName,
		string? filter = null,
		int maxCount = 50,
		CancellationToken cancellationToken = default) {
		if (maxCount <= 0 || string.IsNullOrWhiteSpace(propertyName)) {
			return Task.FromResult(new PropertyValueSuggestionResult([], true));
		}

		var trimmedName = propertyName.Trim();
		if (!SupportedMediaItemProperties.Contains(trimmedName)) {
			return Task.FromResult(new PropertyValueSuggestionResult([], true));
		}

		var trimmedFilter = filter?.Trim() ?? string.Empty;
		if (this._mediaItemCache.TryGetValue(trimmedName, out var cached)
			&& TryResolveFromCache(cached, trimmedFilter, maxCount, out var cachedResult)) {
			return Task.FromResult(cachedResult);
		}

		// Microsoft.Data.Sqlite のクエリは同期実行されるため、UI スレッドを塞がないようバックグラウンドスレッドで実行する
		return Task.Run(
			() => this.LoadMediaItemPropertyValuesCoreAsync(trimmedName, trimmedFilter, maxCount, cancellationToken),
			cancellationToken);
	}

	/// <inheritdoc />
	public Task<PropertyValueSuggestionResult> GetCustomPropertyValuesAsync(
		int customPropertyId,
		string? filter = null,
		int maxCount = 50,
		CancellationToken cancellationToken = default) {
		if (maxCount <= 0) {
			return Task.FromResult(new PropertyValueSuggestionResult([], true));
		}

		var trimmedFilter = filter?.Trim() ?? string.Empty;
		if (this._customPropertyCache.TryGetValue(customPropertyId, out var cached)
			&& TryResolveFromCache(cached, trimmedFilter, maxCount, out var cachedResult)) {
			return Task.FromResult(cachedResult);
		}

		// Microsoft.Data.Sqlite のクエリは同期実行されるため、UI スレッドを塞がないようバックグラウンドスレッドで実行する
		return Task.Run(
			() => this.LoadCustomPropertyValuesCoreAsync(customPropertyId, trimmedFilter, maxCount, cancellationToken),
			cancellationToken);
	}

	/// <inheritdoc />
	public void Invalidate() {
		this.InvalidateMediaItemCache();
		this.InvalidateCustomPropertyCache();
	}

	/// <summary>
	/// 組み込みプロパティのキャッシュを無効化します。
	/// </summary>
	private void InvalidateMediaItemCache() {
		Interlocked.Increment(ref this._mediaItemVersion);
		this._mediaItemCache.Clear();
	}

	/// <summary>
	/// カスタムプロパティのキャッシュを無効化します。
	/// </summary>
	private void InvalidateCustomPropertyCache() {
		Interlocked.Increment(ref this._customPropertyVersion);
		this._customPropertyCache.Clear();
	}

	/// <summary>
	/// キャッシュ内容から要求結果を返せるかどうかを判定し、可能であれば結果を生成します。
	/// </summary>
	/// <param name="cached">キャッシュ済みの全件または先頭候補。</param>
	/// <param name="trimmedFilter">トリム済みの絞り込み文字列。</param>
	/// <param name="maxCount">返す候補の最大件数。</param>
	/// <param name="result">生成された結果。</param>
	/// <returns>キャッシュから解決できた場合は <see langword="true"/>。</returns>
	private static bool TryResolveFromCache(
		PropertyValueSuggestionResult cached,
		string trimmedFilter,
		int maxCount,
		out PropertyValueSuggestionResult result) {
		if (trimmedFilter.Length == 0) {
			var values = cached.Values.Count <= maxCount
				? cached.Values
				: cached.Values.Take(maxCount).ToArray();
			result = new PropertyValueSuggestionResult(values, cached.IsComplete);
			return true;
		}
		if (cached.IsComplete) {
			var values = cached.Values
				.Where(x => SearchTextNormalizer.Contains(x, trimmedFilter))
				.Take(maxCount)
				.ToArray();
			result = new PropertyValueSuggestionResult(values, true);
			return true;
		}
		result = new PropertyValueSuggestionResult([], false);
		return false;
	}

	/// <summary>
	/// 組み込みプロパティの候補を DB から読み込みます。
	/// </summary>
	/// <param name="propertyName">検証済みのプロパティ名。</param>
	/// <param name="trimmedFilter">トリム済みの絞り込み文字列。</param>
	/// <param name="maxCount">返す候補の最大件数。</param>
	/// <param name="cancellationToken">キャンセル・トークン。</param>
	/// <returns>候補と全件網羅フラグ。</returns>
	private async Task<PropertyValueSuggestionResult> LoadMediaItemPropertyValuesCoreAsync(
		string propertyName,
		string trimmedFilter,
		int maxCount,
		CancellationToken cancellationToken) {
		var versionBeforeQuery = Volatile.Read(ref this._mediaItemVersion);
		var isInitialLoad = trimmedFilter.Length == 0;
		var limit = isInitialLoad ? InitialCacheLimit : maxCount;
		var fetchLimit = limit + 1;

		await using var db = await this._dbFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
		var rows = await QueryMediaItemValuesAsync(db, propertyName, trimmedFilter, fetchLimit, cancellationToken)
			.ConfigureAwait(false);

		var result = BuildResult(rows, limit);
		// クエリ中に無効化が走った場合は古い結果をキャッシュしない
		if (isInitialLoad && Volatile.Read(ref this._mediaItemVersion) == versionBeforeQuery) {
			this._mediaItemCache[propertyName] = result;
		}

		return isInitialLoad
			? new PropertyValueSuggestionResult(
				result.Values.Count <= maxCount ? result.Values : result.Values.Take(maxCount).ToArray(),
				result.IsComplete)
			: result;
	}

	/// <summary>
	/// カスタムプロパティの候補を DB から読み込みます。
	/// </summary>
	/// <param name="customPropertyId">カスタムプロパティ ID。</param>
	/// <param name="trimmedFilter">トリム済みの絞り込み文字列。</param>
	/// <param name="maxCount">返す候補の最大件数。</param>
	/// <param name="cancellationToken">キャンセル・トークン。</param>
	/// <returns>候補と全件網羅フラグ。</returns>
	private async Task<PropertyValueSuggestionResult> LoadCustomPropertyValuesCoreAsync(
		int customPropertyId,
		string trimmedFilter,
		int maxCount,
		CancellationToken cancellationToken) {
		var versionBeforeQuery = Volatile.Read(ref this._customPropertyVersion);
		var isInitialLoad = trimmedFilter.Length == 0;
		var limit = isInitialLoad ? InitialCacheLimit : maxCount;
		var fetchLimit = limit + 1;

		await using var db = await this._dbFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
		var rows = await QueryCustomPropertyValuesAsync(db, customPropertyId, trimmedFilter, fetchLimit, cancellationToken)
			.ConfigureAwait(false);

		var result = BuildResult(rows, limit);
		// クエリ中に無効化が走った場合は古い結果をキャッシュしない
		if (isInitialLoad && Volatile.Read(ref this._customPropertyVersion) == versionBeforeQuery) {
			this._customPropertyCache[customPropertyId] = result;
		}

		return isInitialLoad
			? new PropertyValueSuggestionResult(
				result.Values.Count <= maxCount ? result.Values : result.Values.Take(maxCount).ToArray(),
				result.IsComplete)
			: result;
	}

	/// <summary>
	/// 取得した生データから空白行を除外し、上限と全件網羅フラグを判定して結果を組み立てます。
	/// </summary>
	/// <param name="rows">上限 + 1 件まで取得した生データ。</param>
	/// <param name="limit">保持する最大件数。</param>
	/// <returns>整形後の候補結果。</returns>
	private static PropertyValueSuggestionResult BuildResult(IReadOnlyList<string> rows, int limit) {
		var isComplete = rows.Count <= limit;
		var values = rows
			.Take(limit)
			.Where(x => !string.IsNullOrWhiteSpace(x))
			.ToArray();
		return new PropertyValueSuggestionResult(values, isComplete);
	}

	/// <summary>
	/// 組み込みプロパティの候補一覧を DB から問い合わせます。
	/// </summary>
	/// <param name="db">データベースコンテキスト。</param>
	/// <param name="propertyName">プロパティ名。</param>
	/// <param name="trimmedFilter">絞り込み文字列（空の場合は全件対象）。</param>
	/// <param name="fetchLimit">取得上限（網羅判定のため要求件数 + 1）。</param>
	/// <param name="cancellationToken">キャンセル・トークン。</param>
	/// <returns>取得した値一覧。</returns>
	private static Task<List<string>> QueryMediaItemValuesAsync(
		MediaDeckDbContext db,
		string propertyName,
		string trimmedFilter,
		int fetchLimit,
		CancellationToken cancellationToken) {
		var hasFilter = trimmedFilter.Length > 0;
		var pattern = hasFilter ? SqliteLikePattern.Contains(trimmedFilter) : string.Empty;

		if (string.Equals(propertyName, nameof(MediaItem.FilePath), StringComparison.OrdinalIgnoreCase)) {
			var query = db.MediaItems.AsNoTracking().Where(m => m.FilePath != string.Empty);
			if (hasFilter) {
				query = query.Where(m => EF.Functions.Like(m.FilePath, pattern, SqliteLikePattern.EscapeCharacter));
			}
			return query
				.OrderBy(m => m.FilePath)
				.Select(m => m.FilePath)
				.Take(fetchLimit)
				.ToListAsync(cancellationToken);
		}

		if (string.Equals(propertyName, nameof(MediaItem.DirectoryPath), StringComparison.OrdinalIgnoreCase)) {
			var query = db.MediaItems.AsNoTracking().Where(m => m.DirectoryPath != string.Empty);
			if (hasFilter) {
				query = query.Where(m => EF.Functions.Like(m.DirectoryPath, pattern, SqliteLikePattern.EscapeCharacter));
			}
			return query
				.GroupBy(m => m.DirectoryPath)
				.OrderByDescending(g => g.Count())
				.ThenBy(g => g.Key)
				.Select(g => g.Key)
				.Take(fetchLimit)
				.ToListAsync(cancellationToken);
		}

		if (string.Equals(propertyName, nameof(MediaItem.Description), StringComparison.OrdinalIgnoreCase)) {
			var query = db.MediaItems.AsNoTracking().Where(m => m.Description != string.Empty && m.Description.Trim() != string.Empty);
			if (hasFilter) {
				query = query.Where(m => EF.Functions.Like(m.Description, pattern, SqliteLikePattern.EscapeCharacter));
			}
			return query
				.GroupBy(m => EF.Functions.Collate(m.Description, NoCaseCollation))
				.OrderByDescending(g => g.Count())
				.ThenBy(g => g.Key)
				.Select(g => g.Key)
				.Take(fetchLimit)
				.ToListAsync(cancellationToken);
		}

		if (string.Equals(propertyName, nameof(MediaItem.CameraMake), StringComparison.OrdinalIgnoreCase)) {
			var query = db.MediaItems.AsNoTracking().Where(m => m.CameraMake != null && m.CameraMake.Trim() != string.Empty);
			if (hasFilter) {
				query = query.Where(m => EF.Functions.Like(m.CameraMake!, pattern, SqliteLikePattern.EscapeCharacter));
			}
			return query
				.GroupBy(m => EF.Functions.Collate(m.CameraMake!, NoCaseCollation))
				.OrderByDescending(g => g.Count())
				.ThenBy(g => g.Key)
				.Select(g => g.Key)
				.Take(fetchLimit)
				.ToListAsync(cancellationToken);
		}

		if (string.Equals(propertyName, nameof(MediaItem.CameraModel), StringComparison.OrdinalIgnoreCase)) {
			var query = db.MediaItems.AsNoTracking().Where(m => m.CameraModel != null && m.CameraModel.Trim() != string.Empty);
			if (hasFilter) {
				query = query.Where(m => EF.Functions.Like(m.CameraModel!, pattern, SqliteLikePattern.EscapeCharacter));
			}
			return query
				.GroupBy(m => EF.Functions.Collate(m.CameraModel!, NoCaseCollation))
				.OrderByDescending(g => g.Count())
				.ThenBy(g => g.Key)
				.Select(g => g.Key)
				.Take(fetchLimit)
				.ToListAsync(cancellationToken);
		}

		// LensModel
		var lensQuery = db.MediaItems.AsNoTracking().Where(m => m.LensModel != null && m.LensModel.Trim() != string.Empty);
		if (hasFilter) {
			lensQuery = lensQuery.Where(m => EF.Functions.Like(m.LensModel!, pattern, SqliteLikePattern.EscapeCharacter));
		}
		return lensQuery
			.GroupBy(m => EF.Functions.Collate(m.LensModel!, NoCaseCollation))
			.OrderByDescending(g => g.Count())
			.ThenBy(g => g.Key)
			.Select(g => g.Key)
			.Take(fetchLimit)
			.ToListAsync(cancellationToken);
	}

	/// <summary>
	/// 文字型カスタムプロパティの候補一覧を DB から問い合わせます。
	/// </summary>
	/// <param name="db">データベースコンテキスト。</param>
	/// <param name="customPropertyId">カスタムプロパティ ID。</param>
	/// <param name="trimmedFilter">絞り込み文字列（空の場合は全件対象）。</param>
	/// <param name="fetchLimit">取得上限（網羅判定のため要求件数 + 1）。</param>
	/// <param name="cancellationToken">キャンセル・トークン。</param>
	/// <returns>取得した値一覧。</returns>
	private static Task<List<string>> QueryCustomPropertyValuesAsync(
		MediaDeckDbContext db,
		int customPropertyId,
		string trimmedFilter,
		int fetchLimit,
		CancellationToken cancellationToken) {
		var query = db.MediaItemCustomProperties
			.AsNoTracking()
			.Where(x => x.CustomPropertyId == customPropertyId && x.Value != null && x.Value.Trim() != string.Empty);
		if (trimmedFilter.Length > 0) {
			var pattern = SqliteLikePattern.Contains(trimmedFilter);
			query = query.Where(x => EF.Functions.Like(x.Value!, pattern, SqliteLikePattern.EscapeCharacter));
		}
		return query
			.GroupBy(x => EF.Functions.Collate(x.Value!, NoCaseCollation))
			.OrderByDescending(g => g.Count())
			.ThenBy(g => g.Key)
			.Select(g => g.Key)
			.Take(fetchLimit)
			.ToListAsync(cancellationToken);
	}
}