using System.Globalization;
using GenJsonConfig.Attributes;
using MediaDeck.Composition.Interfaces.Files;

namespace MediaDeck.Core.Models.Files.Filter.FilterItemObjects;

/// <summary>
/// 座標に関するフィルターアイテムオブジェクト
/// </summary>
/// <remarks>
/// どのプロパティに値を代入するかで複数の役割を持つ（複数に値がある場合は上から順に優先する）
/// ・地名フィルター（<see cref="Text"/>）
/// ・座標情報を含むか否かのフィルター（<see cref="Contains"/>）
/// ・座標範囲フィルター（<see cref="South"/> / <see cref="North"/> / <see cref="West"/> / <see cref="East"/>）
/// </remarks>
[GenerateJsonConfigDto]
[JsonConfigDerivedType("location")]
[Inject(InjectServiceLifetime.Transient)]
public class LocationFilterItemObject : IFilterItemObject {
	/// <summary>
	/// 表示名
	/// </summary>
	public string DisplayName {
		get {
			if (this.Text != null) {
				return $"Includes {this.Text} in place name";
			}
			if (this.Contains is { } b) {
				return b ? "Contains coordinate information" : "Does not contain coordinate information";
			}
			if (this.TryGetRange(out var south, out var north, out var west, out var east)) {
				return string.Create(CultureInfo.InvariantCulture, $"Latitude {south} to {north}, longitude {west} to {east}");
			}

			return "Error";
		}
	}

	/// <summary>
	/// 地名に含まれる文字列
	/// </summary>
	public string? Text {
		get;
		set;
	}

	/// <summary>
	/// 座標情報を含む/含まない
	/// </summary>
	public bool? Contains {
		get;
		set;
	}

	/// <summary>
	/// 座標範囲の南端の緯度（度）
	/// </summary>
	/// <remarks>
	/// 以前は左上・右下の座標を <c>IGpsLocation</c> 型の <c>LeftTop</c> / <c>RightBottom</c> で持っていたが、インターフェース型は JSON から読み込めないため、
	/// 数値の 4 項目に置き換えた。項目名を変えたのは、古いバージョンがこの設定を読んだときに未知の項目として無視させ、読み込みに失敗させないため。
	/// </remarks>
	public double? South {
		get;
		set;
	}

	/// <summary>
	/// 座標範囲の北端の緯度（度）
	/// </summary>
	public double? North {
		get;
		set;
	}

	/// <summary>
	/// 座標範囲の西端の経度（度）
	/// </summary>
	/// <remarks>
	/// <see cref="East"/> より大きい場合は、経度 180 度の線をまたぐ範囲（西端から 180 度を越えて東端まで）として扱う。
	/// </remarks>
	public double? West {
		get;
		set;
	}

	/// <summary>
	/// 座標範囲の東端の経度（度）
	/// </summary>
	public double? East {
		get;
		set;
	}

	public LocationFilterItemObject() {
	}

	/// <summary>
	/// 座標範囲がすべて指定されている場合に、その範囲を取得します。
	/// </summary>
	/// <remarks>
	/// 南端と北端は、逆に指定されていても小さい方を南端として返す。西端と東端はそのまま返す（<see cref="West"/> を参照）。
	/// </remarks>
	/// <param name="south">南端の緯度。</param>
	/// <param name="north">北端の緯度。</param>
	/// <param name="west">西端の経度。</param>
	/// <param name="east">東端の経度。</param>
	/// <returns>4 項目すべてに値がある場合は <see langword="true"/>。</returns>
	public bool TryGetRange(out double south, out double north, out double west, out double east) {
		if (this.South is not { } s || this.North is not { } n || this.West is not { } w || this.East is not { } e) {
			south = north = west = east = 0;
			return false;
		}
		south = Math.Min(s, n);
		north = Math.Max(s, n);
		west = w;
		east = e;
		return true;
	}
}