namespace MediaDeck.MediaItemTypes.Video.Models;

/// <summary>
/// 動画一括サムネイル抽出位置の指定方法。
/// </summary>
public enum VideoBulkThumbnailMode {
	/// <summary>
	/// 開始から N 秒地点。
	/// </summary>
	Seconds,
	/// <summary>
	/// 全体長の N% 地点。
	/// </summary>
	Percentage,
	/// <summary>
	/// 動画の全体から、ファイルごとにランダムに選んだ地点。
	/// </summary>
	Random
}