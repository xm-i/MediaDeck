using System.Globalization;
using GenJsonConfig.Attributes;
using MediaDeck.Composition.Interfaces.Files;

namespace MediaDeck.Core.Models.Files.Filter.FilterItemObjects;

/// <summary>
/// ファイルサイズ範囲フィルターアイテムオブジェクト
/// </summary>
[GenerateJsonConfigDto]
[JsonConfigDerivedType("fileSize")]
[Inject(InjectServiceLifetime.Transient)]
public class FileSizeFilterItemObject : IFilterItemObject {
	/// <summary>
	/// 表示名
	/// </summary>
	public string DisplayName {
		get {
			return string.Create(CultureInfo.InvariantCulture, $"File size is {this.MinBytes} to {this.MaxBytes} bytes");
		}
	}

	/// <summary>
	/// 最小サイズ（バイト、以上）。<c>null</c> の場合は下限なし
	/// </summary>
	public long? MinBytes {
		get;
		set;
	}

	/// <summary>
	/// 最大サイズ（バイト、以下）。<c>null</c> の場合は上限なし
	/// </summary>
	public long? MaxBytes {
		get;
		set;
	}
}