using GenJsonConfig.Attributes;
using MediaDeck.Common.Utilities;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces.MediaItemTypes.Models;

namespace MediaDeck.MediaItemTypes.Base.Models;

/// <summary>
/// 標準的な外部プログラム実行設定（パスと引数）を保持するオブジェクト。
/// </summary>
[GenerateJsonConfigDto]
[JsonConfigDerivedType("default")]
[Inject(InjectServiceLifetime.Transient)]
public class DefaultExecutionProgramObjectModel : IExecutionProgramObjectModel {
	public MediaType MediaType {
		get;
		set;
	}

	// ツール名（表示用）
	public ReactiveProperty<string> Name { get; } = new("");

	// 既定ツールフラグ
	public ReactiveProperty<bool> IsDefault { get; } = new(false);

	public ReactiveProperty<string> Path { get; } = new();

	public ReactiveProperty<string> Args { get; } = new();

	/// <summary>
	/// 位置を指定して開くとき（動画の「サムネイルの位置から開く」など）に使う起動引数。
	/// 空の場合、このプログラムは位置を指定して開く対象にしない。
	/// </summary>
	public ReactiveProperty<string> PositionArgs { get; } = new(string.Empty);

	/// <summary>
	/// 位置を指定して開く引数（<see cref="PositionArgs"/>）が設定されているかどうか。
	/// </summary>
	public bool HasPositionArgs {
		get {
			return !string.IsNullOrWhiteSpace(this.PositionArgs.Value);
		}
	}

	/// <summary>
	/// 起動引数を組み立てます。開始位置があり、位置を指定して開く引数が設定されている場合はそちらを使い、
	/// それ以外は通常の起動引数を使います。
	/// </summary>
	/// <param name="filePath">対象ファイルのフルパス。</param>
	/// <param name="startTime">開始位置。通常どおり開く場合は null。</param>
	/// <returns>起動引数。</returns>
	public string BuildArguments(string filePath, TimeSpan? startTime) {
		if (startTime is { } time && this.HasPositionArgs) {
			return ArgumentPlaceholderResolver.Resolve(this.PositionArgs.Value, filePath, time);
		}
		return ArgumentPlaceholderResolver.Resolve(this.Args.Value ?? string.Empty, filePath);
	}
}