using System.Globalization;
using System.Linq.Expressions;
using GenJsonConfig.Attributes;
using MediaDeck.Composition.Interfaces.Files;
using MediaDeck.Composition.Tables;

namespace MediaDeck.Core.Models.Files.SearchConditions;

/// <summary>
/// 地図の表示範囲（緯度・経度の矩形）に位置情報が入るメディアアイテムを探す検索条件。
/// </summary>
/// <remarks>
/// 経度は地図をスクロールすると ±180 を超えたり、日付変更線をまたいで西端が東端より大きくなったりするため、
/// -180〜180 に正規化してから範囲を判定します。範囲の幅が 360 度以上の場合は経度で絞り込みません。
/// </remarks>
[GenerateJsonConfigDto]
[JsonConfigDerivedType("geobounds")]
[Inject(InjectServiceLifetime.Transient)]
public class GeoBoundsSearchCondition : IExcludableSearchCondition {
	/// <summary>
	/// 一致するものを除外する条件かどうか
	/// </summary>
	public bool IsExcluded {
		get;
		set;
	}

	/// <summary>
	/// 北端の緯度
	/// </summary>
	public double North {
		get;
		set;
	}

	/// <summary>
	/// 南端の緯度
	/// </summary>
	public double South {
		get;
		set;
	}

	/// <summary>
	/// 西端の経度
	/// </summary>
	public double West {
		get;
		set;
	}

	/// <summary>
	/// 東端の経度
	/// </summary>
	public double East {
		get;
		set;
	}

	/// <inheritdoc />
	public string DisplayText {
		get {
			return string.Create(CultureInfo.InvariantCulture, $"{(this.IsExcluded ? "NOT " : string.Empty)}GeoBounds=N{this.North:0.####},S{this.South:0.####},W{this.West:0.####},E{this.East:0.####}");
		}
	}

	/// <inheritdoc />
	public Expression<Func<MediaItem, bool>>? WherePredicate {
		get {
			var north = Math.Max(this.North, this.South);
			var south = Math.Min(this.North, this.South);
			if (!TryGetLongitudeRange(this.West, this.East, out var west, out var east)) {
				return m => m.Latitude != null && m.Longitude != null && m.Latitude >= south && m.Latitude <= north;
			}
			if (west <= east) {
				return m => m.Latitude != null && m.Longitude != null && m.Latitude >= south && m.Latitude <= north
					&& m.Longitude >= west && m.Longitude <= east;
			}
			// 日付変更線をまたぐ範囲
			return m => m.Latitude != null && m.Longitude != null && m.Latitude >= south && m.Latitude <= north
				&& (m.Longitude >= west || m.Longitude <= east);
		}
	}

	/// <inheritdoc />
	public bool IsMatchForSuggest(string searchWord) {
		return false;
	}

	/// <inheritdoc />
	public IExcludableSearchCondition WithExcluded(bool isExcluded) {
		return new GeoBoundsSearchCondition {
			North = this.North,
			South = this.South,
			West = this.West,
			East = this.East,
			IsExcluded = isExcluded
		};
	}

	/// <summary>
	/// 西端・東端の経度を -180〜180 に正規化します。
	/// </summary>
	/// <param name="west">西端の経度（地図の表示範囲のまま）</param>
	/// <param name="east">東端の経度（地図の表示範囲のまま）</param>
	/// <param name="normalizedWest">正規化した西端の経度</param>
	/// <param name="normalizedEast">正規化した東端の経度（日付変更線をまたぐ場合は西端より小さくなる）</param>
	/// <returns>経度で絞り込む場合は true。範囲の幅が 360 度以上で、すべての経度が入る場合は false</returns>
	public static bool TryGetLongitudeRange(double west, double east, out double normalizedWest, out double normalizedEast) {
		normalizedWest = NormalizeLongitude(west);
		normalizedEast = NormalizeLongitude(east);
		var width = east - west;
		if (width < 0) {
			// 日付変更線をまたいで、東端が -180〜180 に正規化されている
			width += 360;
		}
		return width < 360;
	}

	/// <summary>
	/// 経度を -180〜180 の範囲に正規化します（180 はそのまま 180 にします）。
	/// </summary>
	/// <param name="longitude">経度</param>
	/// <returns>正規化した経度</returns>
	public static double NormalizeLongitude(double longitude) {
		if (longitude is >= -180 and <= 180) {
			return longitude;
		}
		var normalized = (longitude + 180) % 360;
		if (normalized < 0) {
			normalized += 360;
		}
		return normalized - 180;
	}
}