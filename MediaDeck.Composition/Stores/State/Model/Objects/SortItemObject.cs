using System.ComponentModel;
using GenJsonConfig.Attributes;
using MediaDeck.Composition.Enum;

namespace MediaDeck.Composition.Stores.State.Model.Objects;

[Inject(InjectServiceLifetime.Transient)]
[GenerateJsonConfigDto]
public class SortItemObject {
	/// <summary>
	/// ソートキー
	/// </summary>
	public SortItemKey SortItemKey {
		get;
		set;
	}

	/// <summary>
	/// ソート方向
	/// </summary>
	public ListSortDirection Direction {
		get;
		set;
	}

	/// <summary>
	/// 並べ替えに使うカスタムプロパティの ID。<see cref="SortItemKey"/> が <see cref="SortItemKey.CustomProperty"/> のときだけ使う
	/// </summary>
	public int? CustomPropertyId {
		get;
		set;
	}

	public bool Equals(SortItemObject? other) {
		if (other is null) {
			return false;
		}

		if (ReferenceEquals(this, other)) {
			return true;
		}

		return this.SortItemKey == other.SortItemKey && this.Direction == other.Direction && this.CustomPropertyId == other.CustomPropertyId;
	}

	public override bool Equals(object? obj) {
		if (obj is null) {
			return false;
		}

		if (ReferenceEquals(this, obj)) {
			return true;
		}

		return obj is SortItemObject sic && this.Equals(sic);
	}

	public override int GetHashCode() {
		return HashCode.Combine(this.SortItemKey, this.Direction, this.CustomPropertyId);
	}
}