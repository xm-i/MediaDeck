namespace MediaDeck.Common.Utilities;

/// <summary>
/// 中身がクラウドにしかないファイル（OneDrive の「オンラインのみ」など）を判定し、ダウンロードするユーティリティクラスです。
/// </summary>
public static class CloudOnlyFileUtility {
	/// <summary>
	/// 開いただけで中身がダウンロードされるファイルの属性（FILE_ATTRIBUTE_RECALL_ON_OPEN）。.NET の列挙型にはない。
	/// </summary>
	private const FileAttributes RecallOnOpen = (FileAttributes)0x00040000;

	/// <summary>
	/// 中身を読むとダウンロードされるファイルの属性（FILE_ATTRIBUTE_RECALL_ON_DATA_ACCESS）。.NET の列挙型にはない。
	/// </summary>
	private const FileAttributes RecallOnDataAccess = (FileAttributes)0x00400000;

	/// <summary>
	/// ダウンロードのために、1 回に読み進めるバイト数。
	/// </summary>
	private const int DownloadBufferSize = 1024 * 1024;

	/// <summary>
	/// ファイルの属性から、中身がクラウドにしかないかどうかを判定します。
	/// </summary>
	/// <param name="attributes">ファイルの属性。</param>
	/// <returns>中身を読むとダウンロードが必要になるファイルの場合は <c>true</c>。フォルダーの場合は常に <c>false</c>。</returns>
	public static bool IsCloudOnly(FileAttributes attributes) {
		return (attributes & FileAttributes.Directory) == 0
			&& (attributes & (RecallOnOpen | RecallOnDataAccess)) != 0;
	}

	/// <summary>
	/// 指定したファイルの中身がクラウドにしかないかどうかを判定します。属性だけを見るため、ダウンロードは起きません。
	/// </summary>
	/// <param name="filePath">ファイルのパス。</param>
	/// <returns>中身がクラウドにしかない場合は <c>true</c>。ファイルがない場合や、属性を読めない場合は <c>false</c>。</returns>
	public static bool IsCloudOnly(string filePath) {
		try {
			// 見つからないファイルの属性は -1（すべてのビットが立った値）になる
			var file = new FileInfo(filePath);
			return file.Exists && IsCloudOnly(file.Attributes);
		} catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException) {
			return false;
		}
	}

	/// <summary>
	/// ファイルを最後まで読み、クラウドにしかない中身を PC にダウンロードします。
	/// 時間の上限がある処理（ffprobe など）の途中でダウンロードを待たないよう、解析の前に呼び出します。
	/// </summary>
	/// <param name="filePath">ファイルのパス。</param>
	/// <param name="cancellationToken">キャンセルトークン。</param>
	/// <exception cref="IOException">ダウンロードできなかった場合（OneDrive が止まっている、ネットワークにつながっていないなど）。</exception>
	public static async Task DownloadAsync(string filePath, CancellationToken cancellationToken = default) {
		await using var stream = new FileStream(
			filePath,
			FileMode.Open,
			FileAccess.Read,
			FileShare.ReadWrite | FileShare.Delete,
			bufferSize: 0,
			FileOptions.Asynchronous | FileOptions.SequentialScan);
		var buffer = new byte[DownloadBufferSize];
		while (await stream.ReadAsync(buffer, cancellationToken).ConfigureAwait(false) > 0) {
		}
	}
}