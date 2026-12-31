using GenJsonConfig.Attributes;
using MediaDeck.Common.Utilities;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Exceptions;
using MediaDeck.Composition.Interfaces.MediaItemTypes.Models;

namespace MediaDeck.MediaItemTypes.Base.Models;

/// <summary>
/// 標準的な実行設定（実行方法と、外部プログラムのパス・引数）を保持するオブジェクト。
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

	/// <summary>
	/// 実行方法。「MediaDeck 内で開く」の場合、<see cref="Path"/> と引数は使わない。
	/// </summary>
	public ReactiveProperty<ExecutionType> ExecutionType { get; } = new(Composition.Enum.ExecutionType.External);

	public ReactiveProperty<string> Path { get; } = new();

	public ReactiveProperty<string> Args { get; } = new();

	/// <summary>
	/// 位置を指定して開くとき（動画の「サムネイルの位置から再生」、PDF・アーカイブの「サムネイルのページから表示」など）に使う起動引数。
	/// 空の場合、このプログラムは位置を指定して開く対象にしない。
	/// </summary>
	public ReactiveProperty<string> PositionArgs { get; } = new(string.Empty);

	/// <summary>
	/// 実行方法が「MediaDeck 内で開く」かどうか。
	/// </summary>
	public bool IsInternal {
		get {
			return this.ExecutionType.Value == Composition.Enum.ExecutionType.Internal;
		}
	}

	/// <summary>
	/// 起動するプログラムのパス（<see cref="Path"/>）が設定されているかどうか。
	/// </summary>
	public bool HasPath {
		get {
			return !string.IsNullOrWhiteSpace(this.Path.Value);
		}
	}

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
	/// <param name="startPosition">開始位置。通常どおり開く場合は null。</param>
	/// <returns>起動引数。</returns>
	/// <exception cref="MissingPathPlaceholderException">使う起動引数が空でなく、<c>{path}</c> を含まない場合。</exception>
	public string BuildArguments(string filePath, StartPosition? startPosition) {
		if (startPosition is { } position && this.HasPositionArgs) {
			this.EnsurePathPlaceholder(this.PositionArgs.Value);
			return ArgumentPlaceholderResolver.Resolve(this.PositionArgs.Value, filePath, position);
		}
		var args = this.Args.Value ?? string.Empty;
		this.EnsurePathPlaceholder(args);
		return ArgumentPlaceholderResolver.Resolve(args, filePath);
	}

	/// <summary>
	/// 起動引数が設定されているのに <c>{path}</c> がない場合に例外を送出します。
	/// <c>{path}</c> がないとファイルが外部プログラムに渡らないため、起動せずに利用者へ知らせます。
	/// </summary>
	/// <param name="template">使う起動引数のテンプレート。</param>
	/// <exception cref="MissingPathPlaceholderException"><paramref name="template"/> が空でなく、<c>{path}</c> を含まない場合。</exception>
	private void EnsurePathPlaceholder(string template) {
		if (ArgumentPlaceholderResolver.IsMissingPathPlaceholder(template)) {
			throw new MissingPathPlaceholderException(this.GetDisplayName());
		}
	}

	/// <summary>
	/// 利用者に見せるプログラムの名前を返します。名前が空の場合はプログラムのファイル名を使います。
	/// </summary>
	/// <returns>プログラムの名前。名前もパスも空の場合は空文字列。</returns>
	public string GetDisplayName() {
		if (!string.IsNullOrWhiteSpace(this.Name.Value)) {
			return this.Name.Value;
		}
		return System.IO.Path.GetFileName(this.Path.Value ?? string.Empty);
	}
}