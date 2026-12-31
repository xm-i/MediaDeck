using System.Diagnostics;
using MediaDeck.Common.Base;
using MediaDeck.Composition.Database;
using MediaDeck.Composition.Objects;
using MediaDeck.Composition.Tables;
using MediaDeck.Core.Models.NotificationDispatcher;
using Microsoft.Extensions.Logging;

namespace MediaDeck.Core.Services.Geocoding;

/// <summary>
/// 登録済みの <see cref="Position"/> レコードに対してオフライン逆ジオコーディングを一括実行するサービスです。
/// </summary>
[Inject(InjectServiceLifetime.Singleton, typeof(IBatchReverseGeocodingService))]
public sealed class BatchReverseGeocodingService : ServiceBase, IBatchReverseGeocodingService {
	private const int BatchSize = 100;
	private const int ProgressIntervalMs = 100;

	private readonly IDbContextFactory<MediaDeckDbContext> _dbFactory;
	private readonly IDatabaseWriteCoordinator _databaseWriteCoordinator;
	private readonly IReverseGeocodingService _reverseGeocodingService;
	private readonly ILogger<BatchReverseGeocodingService> _logger;
	private readonly SemaphoreSlim _runLock;
	private readonly Lock _ctsSync = new();
	private readonly ReactiveProperty<bool> _isRunning;
	private readonly ReactiveProperty<BatchReverseGeocodingProgress> _progress;
	private CancellationTokenSource? _activeCts;

	/// <summary>
	/// <see cref="BatchReverseGeocodingService"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="dbFactory">データベースコンテキストファクトリー。</param>
	/// <param name="databaseWriteCoordinator">データベース書き込み直列化サービス。</param>
	/// <param name="reverseGeocodingService">逆ジオコーディングサービス。</param>
	/// <param name="logger">ロガー。</param>
	public BatchReverseGeocodingService(
		IDbContextFactory<MediaDeckDbContext> dbFactory,
		IDatabaseWriteCoordinator databaseWriteCoordinator,
		IReverseGeocodingService reverseGeocodingService,
		ILogger<BatchReverseGeocodingService> logger) {
		this._dbFactory = dbFactory;
		this._databaseWriteCoordinator = databaseWriteCoordinator;
		this._reverseGeocodingService = reverseGeocodingService;
		this._logger = logger;
		this._runLock = new SemaphoreSlim(1, 1).AddTo(this.CompositeDisposable);
		this._isRunning = new ReactiveProperty<bool>(false).AddTo(this.CompositeDisposable);
		this._progress = new ReactiveProperty<BatchReverseGeocodingProgress>(BatchReverseGeocodingProgress.Empty).AddTo(this.CompositeDisposable);
		this.IsRunning = this._isRunning.ToReadOnlyReactiveProperty().AddTo(this.CompositeDisposable);
		this.Progress = this._progress.ToReadOnlyReactiveProperty().AddTo(this.CompositeDisposable);
	}

	/// <inheritdoc />
	public ReadOnlyReactiveProperty<bool> IsRunning {
		get;
	}

	/// <inheritdoc />
	public ReadOnlyReactiveProperty<BatchReverseGeocodingProgress> Progress {
		get;
	}

	/// <inheritdoc />
	public async Task<BatchReverseGeocodingCounts> GetCountsAsync(CancellationToken cancellationToken = default) {
		await using var db = await this._dbFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
		var total = await db.Positions.AsNoTracking().CountAsync(cancellationToken).ConfigureAwait(false);
		var unacquired = await db.Positions.AsNoTracking().CountAsync(p => !p.IsAcquired, cancellationToken).ConfigureAwait(false);
		return new BatchReverseGeocodingCounts(total, unacquired);
	}

	/// <inheritdoc />
	public async Task<BatchReverseGeocodingResult> RunAsync(
		bool onlyUnacquired,
		IProgress<BatchReverseGeocodingProgress>? progress = null,
		CancellationToken cancellationToken = default) {
		if (this.DisposeState != DisposeState.NotDisposed) {
			return new BatchReverseGeocodingResult(BatchReverseGeocodingStatus.Failed);
		}

		if (!await this._runLock.WaitAsync(0, cancellationToken).ConfigureAwait(false)) {
			return new BatchReverseGeocodingResult(BatchReverseGeocodingStatus.AlreadyInProgress);
		}

		using var runCts = new CancellationTokenSource();
		lock (this._ctsSync) {
			this._activeCts = runCts;
		}

		var totalCount = 0;
		var processedCount = 0;
		var resolvedCount = 0;
		var noMatchCount = 0;
		try {
			using var linkedCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, runCts.Token);
			var token = linkedCts.Token;

			if (this.DisposeState == DisposeState.NotDisposed) {
				this._progress.Value = BatchReverseGeocodingProgress.Empty;
				this._isRunning.Value = true;
			}

			var targets = await this.LoadTargetCoordinatesAsync(onlyUnacquired, token).ConfigureAwait(false);
			totalCount = targets.Count;
			this.ReportProgress(new BatchReverseGeocodingProgress(0, totalCount, 0, 0), progress);

			if (totalCount == 0) {
				return new BatchReverseGeocodingResult(BatchReverseGeocodingStatus.Completed);
			}

			var stopwatch = Stopwatch.StartNew();
			var lastReportMs = 0L;

			foreach (var chunk in targets.Chunk(BatchSize)) {
				var resolvedChunk = new List<(double Latitude, double Longitude, ReverseGeocodingResult Result)>(chunk.Length);
				var chunkResolved = 0;
				var chunkNoMatch = 0;

				// 書き込みロックの外で逆ジオコーディングを解決する
				foreach (var (lat, lon) in chunk) {
					token.ThrowIfCancellationRequested();

					ReverseGeocodingResult? geocodeResult;
					if (!IsValidCoordinate(lat, lon)) {
						geocodeResult = new ReverseGeocodingResult(null, [], false);
					} else {
						geocodeResult = await this._reverseGeocodingService
							.ReverseGeocodeAsync(lat, lon, cancellationToken: token)
							.ConfigureAwait(false);
						if (geocodeResult is null) {
							return new BatchReverseGeocodingResult(
								BatchReverseGeocodingStatus.DatabaseUnavailable,
								totalCount,
								processedCount,
								resolvedCount,
								noMatchCount);
						}
					}

					resolvedChunk.Add((lat, lon, geocodeResult));
					if (geocodeResult.Addresses.Count > 0) {
						chunkResolved++;
					} else {
						chunkNoMatch++;
					}

					var elapsedMs = stopwatch.ElapsedMilliseconds;
					if (elapsedMs - lastReportMs >= ProgressIntervalMs) {
						lastReportMs = elapsedMs;
						this.ReportProgress(
							new BatchReverseGeocodingProgress(
								processedCount + resolvedChunk.Count,
								totalCount,
								resolvedCount + chunkResolved,
								noMatchCount + chunkNoMatch),
							progress);
					}
				}

				token.ThrowIfCancellationRequested();
				var (appliedProcessed, appliedResolved, appliedNoMatch) = await this.ApplyChunkAsync(resolvedChunk, onlyUnacquired, token).ConfigureAwait(false);

				processedCount += appliedProcessed;
				resolvedCount += appliedResolved;
				noMatchCount += appliedNoMatch;
				lastReportMs = stopwatch.ElapsedMilliseconds;
				this.ReportProgress(new BatchReverseGeocodingProgress(processedCount, totalCount, resolvedCount, noMatchCount), progress);
			}

			return new BatchReverseGeocodingResult(
				BatchReverseGeocodingStatus.Completed,
				totalCount,
				processedCount,
				resolvedCount,
				noMatchCount);
		} catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) {
			throw;
		} catch (OperationCanceledException) when (runCts.IsCancellationRequested) {
			return new BatchReverseGeocodingResult(
				BatchReverseGeocodingStatus.Canceled,
				totalCount,
				processedCount,
				resolvedCount,
				noMatchCount);
		} catch (Exception ex) {
			this._logger.LogError(ex, "一括逆ジオコーディング中にエラーが発生しました。");
			return new BatchReverseGeocodingResult(
				BatchReverseGeocodingStatus.Failed,
				totalCount,
				processedCount,
				resolvedCount,
				noMatchCount);
		} finally {
			if (this.DisposeState == DisposeState.NotDisposed) {
				this._isRunning.Value = false;
			}

			lock (this._ctsSync) {
				if (ReferenceEquals(this._activeCts, runCts)) {
					this._activeCts = null;
				}
			}

			try {
				this._runLock.Release();
			} catch (ObjectDisposedException) {
				// 破棄済みの場合は無視する
			}

			if (processedCount > 0) {
				FileNotifications.PositionsUpdated.OnNext(Unit.Default);
			}
		}
	}

	/// <inheritdoc />
	public void Cancel() {
		lock (this._ctsSync) {
			try {
				this._activeCts?.Cancel();
			} catch (ObjectDisposedException) {
				// 既に破棄されている場合は無視する
			}
		}
	}

	/// <inheritdoc />
	protected override void Dispose(bool disposing) {
		if (disposing) {
			lock (this._ctsSync) {
				if (this._activeCts is not null) {
					try {
						this._activeCts.Cancel();
					} catch (ObjectDisposedException) {
						// 既に破棄されている場合は無視する
					}
					this._activeCts.Dispose();
					this._activeCts = null;
				}
			}
		}

		base.Dispose(disposing);
	}

	/// <summary>
	/// 処理対象となる座標一覧を読み取ります。
	/// </summary>
	private async Task<List<(double Latitude, double Longitude)>> LoadTargetCoordinatesAsync(bool onlyUnacquired, CancellationToken cancellationToken) {
		await using var db = await this._dbFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
		var query = db.Positions.AsNoTracking();
		if (onlyUnacquired) {
			query = query.Where(p => !p.IsAcquired);
		}

		var rows = await query
			.OrderBy(p => p.Latitude)
			.ThenBy(p => p.Longitude)
			.Select(p => new { p.Latitude, p.Longitude })
			.ToListAsync(cancellationToken)
			.ConfigureAwait(false);

		return rows.Select(x => (x.Latitude, x.Longitude)).ToList();
	}

	/// <summary>
	/// 1 チャンク分の解決結果を 1 トランザクションでデータベースへ反映します。
	/// </summary>
	private Task<(int Processed, int Resolved, int NoMatch)> ApplyChunkAsync(
		IReadOnlyList<(double Latitude, double Longitude, ReverseGeocodingResult Result)> resolvedChunk,
		bool onlyUnacquired,
		CancellationToken cancellationToken) {
		return this._databaseWriteCoordinator.ExecuteAsync(async ct => {
			await using var db = await this._dbFactory.CreateDbContextAsync(ct).ConfigureAwait(false);
			await using var transaction = await db.Database.BeginTransactionAsync(ct).ConfigureAwait(false);

			var lats = resolvedChunk.Select(x => x.Latitude).Distinct().ToList();
			var lons = resolvedChunk.Select(x => x.Longitude).Distinct().ToList();

			var existingPositions = await db.Positions
				.Include(p => p.Addresses)
				.Where(p => lats.Contains(p.Latitude) && lons.Contains(p.Longitude))
				.ToListAsync(ct)
				.ConfigureAwait(false);

			var positionByKey = existingPositions.ToDictionary(p => (p.Latitude, p.Longitude));
			var targets = new List<(Position Position, ReverseGeocodingResult Result)>(resolvedChunk.Count);
			var oldAddresses = new List<PositionAddress>();

			foreach (var item in resolvedChunk) {
				if (!positionByKey.TryGetValue((item.Latitude, item.Longitude), out var position)) {
					continue;
				}
				if (onlyUnacquired && position.IsAcquired) {
					continue;
				}

				targets.Add((position, item.Result));
				if (position.Addresses.Count > 0) {
					oldAddresses.AddRange(position.Addresses);
				}
			}

			// 同一複合主キー (Latitude, Longitude, SequenceNumber) の再登録で EF Core の追跡が衝突しないよう、先に削除を確定する
			if (oldAddresses.Count > 0) {
				db.PositionAddresses.RemoveRange(oldAddresses);
				await db.SaveChangesAsync(ct).ConfigureAwait(false);
			}

			var newAddresses = new List<PositionAddress>();
			var resolved = 0;
			var noMatch = 0;
			foreach (var (position, result) in targets) {
				position.IsAcquired = true;
				position.DisplayName = result.DisplayName;
				for (var i = 0; i < result.Addresses.Count; i++) {
					var address = result.Addresses[i];
					newAddresses.Add(new PositionAddress {
						Latitude = position.Latitude,
						Longitude = position.Longitude,
						SequenceNumber = i,
						Type = address.Type,
						Name = address.Name,
					});
				}
				if (result.Addresses.Count > 0) {
					resolved++;
				} else {
					noMatch++;
				}
			}

			if (newAddresses.Count > 0) {
				db.PositionAddresses.AddRange(newAddresses);
			}
			await db.SaveChangesAsync(ct).ConfigureAwait(false);
			await transaction.CommitAsync(ct).ConfigureAwait(false);

			return (targets.Count, resolved, noMatch);
		}, cancellationToken);
	}

	/// <summary>
	/// 緯度・経度が有効な範囲の有限値かどうかを判定します。
	/// </summary>
	private static bool IsValidCoordinate(double latitude, double longitude) {
		return double.IsFinite(latitude) && latitude is >= -90.0 and <= 90.0 && double.IsFinite(longitude);
	}

	/// <summary>
	/// 進捗情報をリアクティブプロパティおよびコールバックへ通知します。
	/// </summary>
	private void ReportProgress(BatchReverseGeocodingProgress info, IProgress<BatchReverseGeocodingProgress>? progress) {
		if (this.DisposeState == DisposeState.NotDisposed) {
			this._progress.Value = info;
		}
		progress?.Report(info);
	}
}