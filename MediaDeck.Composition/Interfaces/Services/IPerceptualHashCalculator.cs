namespace MediaDeck.Composition.Interfaces.Services;

/// <summary>
/// 画像の知覚ハッシュ（見た目が似ているほど近い値になるハッシュ）を計算するサービス。
/// </summary>
public interface IPerceptualHashCalculator {
	/// <summary>
	/// 画像ファイルの知覚ハッシュ（64 ビット）を計算します。
	/// </summary>
	/// <param name="filePath">画像ファイルのパス</param>
	/// <returns>知覚ハッシュ。読めない画像の場合は null</returns>
	public long? Calculate(string filePath);
}