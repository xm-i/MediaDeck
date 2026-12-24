using System.Globalization;
using System.Text.Json.Serialization;
using MediaDeck.Composition.Tables;

namespace MediaDeck.Core.Models.Maps;

/// <summary>
/// 住所
/// </summary>
public class Address {
	/// <summary>
	/// 親要素
	/// </summary>
	public Address? Parent {
		get;
		set;
	}

	/// <summary>
	/// 場所の種類
	/// </summary>
	public string? Type {
		get;
		set;
	}

	/// <summary>
	/// 場所の名前。住所が未取得・取得不可の座標をまとめた要素では <see langword="null"/>（表示名は表示する側で
	/// <see cref="IsYet"/> / <see cref="IsFailure"/> から言語に合わせて決める）。
	/// </summary>
	public string? Name {
		get;
		set;
	}

	/// <summary>
	/// 未取得の座標か否か
	/// </summary>
	public bool IsYet {
		get;
		set;
	}

	/// <summary>
	/// 取得に失敗した座標か否か
	/// </summary>
	public bool IsFailure {
		get;
		set;
	}

	/// <summary>
	/// 件数（保存の対象外）
	/// </summary>
	[JsonIgnore]
	public int Count {
		get;
	}

	/// <summary>
	/// 子要素（親と互いに参照するため、保存の対象外）
	/// </summary>
	[JsonIgnore]
	public Address[] Children {
		get;
	}

	private static readonly string[] sourceArray = ["postcode", "country_code"];

	/// <summary>
	/// 件数や子要素を持たない住所を作成します。保存した検索条件から住所を復元するときに使います。
	/// </summary>
	public Address() {
		this.Children = [];
	}

	/// <summary>
	/// コンストラクタ
	/// </summary>
	/// <param name="positions">この場所に含まれるPositionテーブルのデータ</param>
	public Address(IEnumerable<Position> positions) : this(null, null, null, positions) { }

	/// <summary>
	/// コンストラクタ子要素作成用
	/// </summary>
	/// <param name="parent">親要素</param>
	/// <param name="type">場所の種類</param>
	/// <param name="name">場所の名前</param>
	/// <param name="positions">この場所に含まれるPositionテーブルのデータ</param>
	private Address(Address? parent, string? type, string? name, IEnumerable<Position> positions) {
		var positionsArray = positions.ToArray();
		this.Parent = parent;
		this.Name = name;
		this.Count = positionsArray.Length;
		this.Type = type;
		var children = positionsArray
			.Where(x => x.Addresses.Count != 0)
			.GroupBy(x => {
				IEnumerable<PositionAddress> q = x.Addresses.OrderByDescending(a => a.SequenceNumber);

				// type指定がある場合はその次の場所からはじめる
				if (type != null) {
					q = q.SkipWhile(pa => pa.Type != type)
						.Skip(1);
				}
				var pos = q
					.FirstOrDefault(pa => !sourceArray.Contains(pa.Type));
				return (pos?.Type, pos?.Name);
			})
			.Where(x => x.Key.Type != null)
			.Select(x => new Address(this, x.Key.Type, x.Key.Name, [.. x]));

		if (positionsArray.Any(x => x.Addresses.Count == 0 && !x.IsAcquired)) {
			children = children.Union([new Address(this, true, false, null, positionsArray.Where(x => x.Addresses.Count == 0 && !x.IsAcquired).ToArray())]);
		}
		if (positionsArray.Any(x => x.Addresses.Count == 0 && x.IsAcquired)) {
			children = children.Union([new Address(this, false, true, null, positionsArray.Where(x => x.Addresses.Count == 0 && x.IsAcquired).ToArray())]);
		}
		this.Children = children.ToArray();
	}

	/// <summary>
	/// コンストラクタ未取得、取得不可用
	/// </summary>
	/// <param name="parent">親要素</param>
	/// <param name="isFailure">未取得レコードか否か</param>
	/// <param name="isYet">取得失敗レコードか否か</param>
	/// <param name="name">場所の名前。未取得・取得不可の座標をまとめる要素では <see langword="null"/>、その下の座標の要素では緯度・経度。</param>
	/// <param name="positions">この場所に含まれるPositionテーブルのデータ</param>
	private Address(Address parent, bool isYet, bool isFailure, string? name, IEnumerable<Position> positions) {
		this.Parent = parent;
		this.Name = name;
		this.Count = positions.Count();
		this.IsYet = isYet;
		this.IsFailure = isFailure;

		// 未取得、取得不可の座標をまとめる要素（名前なし）の下に、座標の一覧を出力する。
		// 座標は表示言語にかかわらず小数点を「.」にする。
		if (name is null) {
			this.Children =
				positions
					.GroupBy(x => (x.Latitude, x.Longitude))
					.Select(x => new Address(this, isYet, isFailure, string.Create(CultureInfo.InvariantCulture, $"{x.Key.Latitude:0.######}, {x.Key.Longitude:0.######}"), [.. x]))
					.ToArray();
		} else {
			this.Children = [];
		}
	}
}