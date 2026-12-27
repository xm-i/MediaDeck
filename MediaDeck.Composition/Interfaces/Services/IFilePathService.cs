namespace MediaDeck.Composition.Interfaces.Services;

public interface IFilePathService {
	/// <summary>
	/// 新しいサムネイルの相対ファイルパスを決めます。拡張子などの末尾は中身に合わせます。
	/// </summary>
	/// <param name="thumbnail">保存するサムネイルの中身</param>
	/// <returns>サムネイル相対ファイルパス</returns>
	public string GetThumbnailRelativeFilePath(byte[] thumbnail);

	/// <summary>
	/// サムネイル絶対ファイルパス取得
	/// </summary>
	/// <param name="thumbRelativePath">サムネイル相対ファイルパス</param>
	/// <returns>サムネイル絶対ファイルパス</returns>
	public string GetThumbnailAbsoluteFilePath(string thumbRelativePath);

	/// <summary>
	/// サムネイル絶対ファイルパス取得
	/// </summary>
	/// <param name="thumbRelativePath">サムネイル相対ファイルパス</param>
	/// <param name="size">サムネイルサイズ</param>
	/// <returns>サムネイル絶対ファイルパス</returns>
	public string GetThumbnailAbsoluteFilePath(string thumbRelativePath, int size);

	/// <summary>
	/// 大きいサムネイル絶対ファイルパス取得
	/// </summary>
	/// <param name="thumbRelativePath">サムネイル相対ファイルパス</param>
	/// <returns>大きいサムネイル絶対ファイルパス</returns>
	public string GetLargeThumbnailAbsoluteFilePath(string thumbRelativePath);

	/// <summary>
	/// 大きいサムネイル絶対ファイルパス取得
	/// </summary>
	/// <param name="thumbRelativePath">サムネイル相対ファイルパス</param>
	/// <param name="size">大きいサムネイルサイズ</param>
	/// <returns>大きいサムネイル絶対ファイルパス</returns>
	public string GetLargeThumbnailAbsoluteFilePath(string thumbRelativePath, int size);

	/// <summary>
	/// サムネイル（小さいサムネイルと、あれば大きいサムネイル）のファイルを削除します。
	/// ファイルが存在しない場合や削除できない場合は、例外を送出せずに無視します。
	/// </summary>
	/// <param name="thumbRelativePath">サムネイル相対ファイルパス（null または空の場合は何もしない）</param>
	/// <param name="size">小さいサムネイルサイズ</param>
	/// <param name="largeSize">大きいサムネイルサイズ（大きいサムネイルがない場合は null）</param>
	public void DeleteThumbnailFiles(string? thumbRelativePath, int size, int? largeSize);
}