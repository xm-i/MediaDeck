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

	/// <summary>
	/// サムネイルに指定された元の画像を残すための、新しい相対ファイルパスを決めます。拡張子は元のファイルに合わせます。
	/// </summary>
	/// <param name="originalFileName">元の画像のファイル名</param>
	/// <returns>元の画像の相対ファイルパス</returns>
	public string GetThumbnailSourceRelativeFilePath(string originalFileName);

	/// <summary>
	/// サムネイルに指定された元の画像の絶対ファイルパスを取得します。
	/// </summary>
	/// <param name="sourceRelativePath">元の画像の相対ファイルパス</param>
	/// <returns>元の画像の絶対ファイルパス</returns>
	public string GetThumbnailSourceAbsoluteFilePath(string sourceRelativePath);

	/// <summary>
	/// サムネイルに指定された元の画像のコピーを削除します。
	/// ファイルが存在しない場合や削除できない場合は、例外を送出せずに無視します。
	/// </summary>
	/// <param name="sourceRelativePath">元の画像の相対ファイルパス（null または空の場合は何もしない）</param>
	public void DeleteThumbnailSourceFile(string? sourceRelativePath);
}