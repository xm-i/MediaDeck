using System.Globalization;
using GenJsonConfig.Attributes;
using MediaDeck.Composition.Interfaces.Files;

namespace MediaDeck.Core.Models.Files.Filter.FilterItemObjects;

/// <summary>
/// 使用回数範囲フィルターアイテムオブジェクト
/// </summary>
[GenerateJsonConfigDto]
[JsonConfigDerivedType("usageCount")]
[Inject(InjectServiceLifetime.Transient)]
public class UsageCountFilterItemObject : IFilterItemObject {
	/// <summary>
	/// 表示名
	/// </summary>
	public string DisplayName {
		get {
			return string.Create(CultureInfo.InvariantCulture, $"Usage count is {this.Min} to {this.Max}");
		}
	}

	/// <summary>
	/// 最小の回数（以上）。<c>null</c> の場合は下限なし
	/// </summary>
	public int? Min {
		get;
		set;
	}

	/// <summary>
	/// 最大の回数（以下）。<c>null</c> の場合は上限なし。0 の場合は、まだ開いていないファイル
	/// </summary>
	public int? Max {
		get;
		set;
	}
}