using MediaDeck.Composition.Database;
using MediaDeck.Composition.Interfaces;
using MediaDeck.Composition.Interfaces.MediaItemTypes.Models;
using MediaDeck.Composition.Interfaces.Primitives;
using MediaDeck.Composition.Objects;
using MediaDeck.Core.Models.Files.SearchConditions;
using MediaDeck.Core.Models.NotificationDispatcher;

namespace MediaDeck.Core.Models.Maps;

/// <summary>
/// メディアアイテムの位置情報（緯度・経度）を手動で設定するクラス。
/// </summary>
/// <remarks>
/// 設定した値は DB にだけ保存し、実ファイルのメタデータは書き換えません。
/// 位置情報はファイル登録時にしかメタデータから読み込まないため、メタデータの再読み込みで上書きされることはありません。
/// </remarks>
[Inject(InjectServiceLifetime.Transient)]
public class MediaItemLocationEditor {
	private readonly IDbContextFactory<MediaDeckDbContext> _dbFactory;
	private readonly IDatabaseWriteCoordinator _databaseWriteCoordinator;
	private readonly ILocationFactory _locationFactory;
	private readonly AppNotificationDispatcher _notificationDispatcher;
	private readonly IStringProvider _stringProvider;
	private readonly IReverseGeocodingService? _reverseGeocodingService;

	/// <summary>
	/// <see cref="MediaItemLocationEditor"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="dbFactory">データベースコンテキストファクトリー。</param>
	/// <param name="databaseWriteCoordinator">データベース書き込み直列化サービス。</param>
	/// <param name="locationFactory">位置情報ファクトリー。</param>
	/// <param name="notificationDispatcher">通知ディスパッチャー。</param>
	/// <param name="stringProvider">文字列リソース。</param>
	/// <param name="reverseGeocodingService">オフライン逆ジオコーディングサービス（省略時は逆ジオコーディングを行わない）。</param>
	public MediaItemLocationEditor(
		IDbContextFactory<MediaDeckDbContext> dbFactory,
		IDatabaseWriteCoordinator databaseWriteCoordinator,
		ILocationFactory locationFactory,
		AppNotificationDispatcher notificationDispatcher,
		IStringProvider stringProvider,
		IReverseGeocodingService? reverseGeocodingService = null) {
		this._dbFactory = dbFactory;
		this._databaseWriteCoordinator = databaseWriteCoordinator;
		this._locationFactory = locationFactory;
		this._notificationDispatcher = notificationDispatcher;
		this._stringProvider = stringProvider;
		this._reverseGeocodingService = reverseGeocodingService;
	}

	/// <summary>
	/// 指定したメディアアイテムの位置情報を設定します。高度は分からないため空にします。
	/// </summary>
	/// <param name="ids">設定するメディアアイテムの ID 一覧。</param>
	/// <param name="loadedModels">読み込み済みのモデル。DB と同じ値に書き換え、画面にすぐ反映させます。</param>
	/// <param name="latitude">緯度（-90〜90）。</param>
	/// <param name="longitude">経度（-180〜180 の外の値は正規化します）。</param>
	/// <param name="cancellationToken">キャンセルトークン。</param>
	/// <returns>DB で更新した件数。</returns>
	public async Task<int> SetLocationAsync(
		IReadOnlyCollection<long> ids,
		IEnumerable<IMediaItemModel> loadedModels,
		double latitude,
		double longitude,
		CancellationToken cancellationToken = default) {
		ArgumentNullException.ThrowIfNull(ids);
		ArgumentNullException.ThrowIfNull(loadedModels);
		if (double.IsNaN(latitude) || latitude is < -90 or > 90) {
			throw new ArgumentOutOfRangeException(nameof(latitude));
		}
		if (double.IsNaN(longitude) || double.IsInfinity(longitude)) {
			throw new ArgumentOutOfRangeException(nameof(longitude));
		}
		if (ids.Count == 0) {
			return 0;
		}
		longitude = GeoBoundsSearchCondition.NormalizeLongitude(longitude);
		var geocodeResult = await PositionGeocodingHelper
			.ResolveIfNeededAsync(this._dbFactory, this._reverseGeocodingService, latitude, longitude, cancellationToken)
			.ConfigureAwait(false);

		var updated = await this._databaseWriteCoordinator.ExecuteAsync(async ct => {
			await using var db = await this._dbFactory.CreateDbContextAsync(ct);
			await using var transaction = await db.Database.BeginTransactionAsync(ct);
			// MediaItem の緯度・経度は Position への外部キーのため、先に Position（および住所）を用意する
			await PositionGeocodingHelper.UpsertPositionAsync(db, latitude, longitude, geocodeResult, ct);
			await db.SaveChangesAsync(ct);
			var count = 0;
			foreach (var chunk in ids.Chunk(DatabaseQueryLimits.IdChunkSize)) {
				count += await db.MediaItems
					.Where(x => chunk.Contains(x.MediaItemId))
					.ExecuteUpdateAsync(s => s
						.SetProperty(x => x.Latitude, latitude)
						.SetProperty(x => x.Longitude, longitude)
						.SetProperty(x => x.Altitude, (double?)null), ct);
			}
			await transaction.CommitAsync(ct);
			return count;
		}, cancellationToken).ConfigureAwait(false);

		var idSet = ids.ToHashSet();
		foreach (var model in loadedModels.Where(x => idSet.Contains(x.Id))) {
			model.Location = this._locationFactory.Create(latitude, longitude);
		}

		if (updated > 0) {
			FileNotifications.PositionsUpdated.OnNext(Unit.Default);
			this._notificationDispatcher.Notify.OnNext(AppNotification.Success(this._stringProvider.GetPluralString("MapViewer_LocationSetFormat", updated)));
		}
		return updated;
	}
}