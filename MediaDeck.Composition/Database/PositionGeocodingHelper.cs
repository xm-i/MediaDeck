using MediaDeck.Composition.Interfaces.Services;
using MediaDeck.Composition.Tables;
using Microsoft.EntityFrameworkCore;

namespace MediaDeck.Composition.Database;

/// <summary>
/// 座標に対する逆ジオコーディング結果の取得判定および <see cref="Position"/> / <see cref="PositionAddress"/> への保存を共通化するヘルパーです。
/// </summary>
public static class PositionGeocodingHelper {
	/// <summary>
	/// 指定座標が未取得（未登録または <see cref="Position.IsAcquired"/> が <see langword="false"/>）の場合のみ逆ジオコーディングを実行します。
	/// 書き込みロックの外側で呼び出してください。
	/// </summary>
	/// <param name="dbFactory">DB コンテキストファクトリー。</param>
	/// <param name="reverseGeocodingService">逆ジオコーディングサービス。<see langword="null"/> の場合は検索を行いません。</param>
	/// <param name="latitude">緯度。</param>
	/// <param name="longitude">経度。</param>
	/// <param name="cancellationToken">キャンセルトークン。</param>
	/// <returns>逆ジオコーディング結果。既に取得済み、サービス未設定、または地理 DB 未配置・読込失敗時は <see langword="null"/>。</returns>
	public static async Task<ReverseGeocodingResult?> ResolveIfNeededAsync(
		IDbContextFactory<MediaDeckDbContext> dbFactory,
		IReverseGeocodingService? reverseGeocodingService,
		double latitude,
		double longitude,
		CancellationToken cancellationToken = default) {
		ArgumentNullException.ThrowIfNull(dbFactory);
		if (reverseGeocodingService is null) {
			return null;
		}

		Position? position;
		await using (var db = await dbFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false)) {
			position = await db.Positions
				.FindAsync([latitude, longitude], cancellationToken)
				.ConfigureAwait(false);
		}

		if (position?.IsAcquired == true) {
			return null;
		}

		return await reverseGeocodingService
			.ReverseGeocodeAsync(latitude, longitude, cancellationToken: cancellationToken)
			.ConfigureAwait(false);
	}

	/// <summary>
	/// トランザクション内で <see cref="Position"/> 行を確保し、未取得かつ逆ジオコーディング結果がある場合のみ住所情報を反映します。
	/// </summary>
	/// <param name="db">データベースコンテキスト。</param>
	/// <param name="latitude">緯度。</param>
	/// <param name="longitude">経度。</param>
	/// <param name="geocodeResult">逆ジオコーディング結果（未取得・DB 未配置時は <see langword="null"/>）。</param>
	/// <param name="cancellationToken">キャンセルトークン。</param>
	public static async Task UpsertPositionAsync(
		MediaDeckDbContext db,
		double latitude,
		double longitude,
		ReverseGeocodingResult? geocodeResult,
		CancellationToken cancellationToken = default) {
		ArgumentNullException.ThrowIfNull(db);

		var position = await db.Positions
			.FindAsync([latitude, longitude], cancellationToken)
			.ConfigureAwait(false);

		if (position is null) {
			position = new Position {
				Latitude = latitude,
				Longitude = longitude,
				Addresses = [],
			};
			if (geocodeResult is not null) {
				ApplyGeocodeResult(position, geocodeResult);
			}
			await db.Positions.AddAsync(position, cancellationToken).ConfigureAwait(false);
			return;
		}

		if (!position.IsAcquired && geocodeResult is not null) {
			var addressesEntry = db.Entry(position).Collection(p => p.Addresses);
			if (db.Entry(position).State != EntityState.Added && !addressesEntry.IsLoaded) {
				// Position.Addresses の getter は未初期化時に InvalidOperationException を送出するため、
				// 既存住所が 0 件でも安全に Clear() できるようロード前に空コレクションで初期化する
				position.Addresses = [];
				await addressesEntry.LoadAsync(cancellationToken).ConfigureAwait(false);
			}
			position.Addresses.Clear();
			ApplyGeocodeResult(position, geocodeResult);
		}
	}

	/// <summary>
	/// 逆ジオコーディング結果を <see cref="Position"/> および <see cref="Position.Addresses"/> へ適用します。
	/// </summary>
	/// <param name="position">反映先の座標エンティティ。</param>
	/// <param name="geocodeResult">反映する逆ジオコーディング結果。</param>
	private static void ApplyGeocodeResult(Position position, ReverseGeocodingResult geocodeResult) {
		position.IsAcquired = true;
		position.DisplayName = geocodeResult.DisplayName;
		for (var i = 0; i < geocodeResult.Addresses.Count; i++) {
			var address = geocodeResult.Addresses[i];
			position.Addresses.Add(new PositionAddress {
				Latitude = position.Latitude,
				Longitude = position.Longitude,
				SequenceNumber = i,
				Type = address.Type,
				Name = address.Name,
			});
		}
	}
}