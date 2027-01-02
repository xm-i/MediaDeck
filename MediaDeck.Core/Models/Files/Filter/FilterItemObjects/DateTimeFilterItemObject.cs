using System.Globalization;
using GenJsonConfig.Attributes;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces.Files;

namespace MediaDeck.Core.Models.Files.Filter.FilterItemObjects;

/// <summary>
/// 日時に関するフィルターアイテムオブジェクト
/// </summary>
/// <remarks>
/// 今日からの長さで決める条件は、日付ではなく長さのまま持ち、絞り込むたびに今日の日付から求め直す。
/// </remarks>
[GenerateJsonConfigDto]
[JsonConfigDerivedType("dateTime")]
[Inject(InjectServiceLifetime.Transient)]
public class DateTimeFilterItemObject : IFilterItemObject {
	/// <summary>
	/// 表示名
	/// </summary>
	public string DisplayName {
		get {
			return this.Mode switch {
				DateTimeFilterMode.Range => string.Create(CultureInfo.InvariantCulture, $"{this.Target} is {this.From:yyyy-MM-dd} to {this.To:yyyy-MM-dd}"),
				DateTimeFilterMode.Within or DateTimeFilterMode.Before => string.Create(CultureInfo.InvariantCulture, $"{this.Target} is {this.Mode} {this.Amount} {this.Unit}"),
				_ => $"{this.Target} {this.Mode}",
			};
		}
	}

	/// <summary>
	/// 比べる日時
	/// </summary>
	public DateTimeFilterTarget Target {
		get;
		set;
	}

	/// <summary>
	/// 絞り込み方
	/// </summary>
	public DateTimeFilterMode Mode {
		get;
		set;
	}

	/// <summary>
	/// 期間の最初の日（この日を含む）。<c>null</c> の場合は下限なし。<see cref="DateTimeFilterMode.Range"/> で使う
	/// </summary>
	public DateOnly? From {
		get;
		set;
	}

	/// <summary>
	/// 期間の最後の日（この日を含む）。<c>null</c> の場合は上限なし。<see cref="DateTimeFilterMode.Range"/> で使う
	/// </summary>
	public DateOnly? To {
		get;
		set;
	}

	/// <summary>
	/// 今日からの長さ。<see cref="DateTimeFilterMode.Within"/> と <see cref="DateTimeFilterMode.Before"/> で使う
	/// </summary>
	public int? Amount {
		get;
		set;
	}

	/// <summary>
	/// 今日からの長さの単位。<see cref="DateTimeFilterMode.Within"/> と <see cref="DateTimeFilterMode.Before"/> で使う
	/// </summary>
	public DateTimeFilterUnit Unit {
		get;
		set;
	}
}