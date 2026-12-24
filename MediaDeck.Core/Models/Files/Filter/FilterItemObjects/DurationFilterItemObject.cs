using GenJsonConfig.Attributes;
using MediaDeck.Common.Utilities;
using MediaDeck.Composition.Interfaces.Files;

namespace MediaDeck.Core.Models.Files.Filter.FilterItemObjects;

/// <summary>
/// 動画の再生時間範囲フィルターアイテムオブジェクト
/// </summary>
[GenerateJsonConfigDto]
[JsonConfigDerivedType("duration")]
[Inject(InjectServiceLifetime.Transient)]
public class DurationFilterItemObject : IFilterItemObject {
	/// <summary>
	/// 表示名
	/// </summary>
	public string DisplayName {
		get {
			if (this.MinSeconds is { } min && this.MaxSeconds is { } max) {
				return $"Duration is {DurationText.Format(min)} to {DurationText.Format(max)}";
			}
			if (this.MinSeconds is { } minOnly) {
				return $"Duration is {DurationText.Format(minOnly)} or longer";
			}
			if (this.MaxSeconds is { } maxOnly) {
				return $"Duration is {DurationText.Format(maxOnly)} or shorter";
			}
			throw new InvalidOperationException();
		}
	}

	/// <summary>
	/// 最小再生時間（秒、以上）。<c>null</c> の場合は下限なし。
	/// </summary>
	public double? MinSeconds {
		get;
		set;
	}

	/// <summary>
	/// 最大再生時間（秒、以下）。<c>null</c> の場合は上限なし。
	/// </summary>
	public double? MaxSeconds {
		get;
		set;
	}

	/// <summary>
	/// <see cref="DurationFilterItemObject"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	public DurationFilterItemObject() {
	}
}