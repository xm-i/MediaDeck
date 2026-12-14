namespace MediaDeck.Core.Models.Files;

/// <summary>
/// ファイル名の判定結果。
/// </summary>
public enum FileNameValidationResult {
	/// <summary>使える。</summary>
	Valid,

	/// <summary>空。</summary>
	Empty,

	/// <summary>使えない文字を含む。</summary>
	InvalidCharacters,

	/// <summary>末尾がピリオドか空白。</summary>
	InvalidEnding,

	/// <summary>予約されている名前（CON など）。</summary>
	Reserved,
}