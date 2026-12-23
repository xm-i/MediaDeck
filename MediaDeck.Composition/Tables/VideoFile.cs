namespace MediaDeck.Composition.Tables;

/// <summary>
/// 動画ファイルテーブル
/// </summary>
public class VideoFile {
	/// <summary>
	/// メディアアイテムID
	/// </summary>
	public long MediaItemId {
		get;
		set;
	}

	/// <summary>
	/// メディアアイテム
	/// </summary>
	public MediaItem MediaItem {
		get {
			return field ?? throw new InvalidOperationException();
		}
		set;
	}

	/// <summary>
	/// 動画の長さ
	/// </summary>
	public double? Duration {
		get;
		set;
	}

	/// <summary>
	/// 回転
	/// </summary>
	public int? Rotation {
		get;
		set;
	}

	/// <summary>
	/// サムネイルに使ったフレームの再生位置（秒）。
	/// 外部の画像をサムネイルにした場合や、記録する前に登録した動画では <c>null</c>。
	/// </summary>
	public double? ThumbnailTime {
		get;
		set;
	}

	/// <summary>
	/// 内蔵プレイヤーで再生をやめた位置（秒）。次に開いたときに続きから再生するために使う。
	/// 再生したことがない場合や、短い動画、ほぼ最後まで見た動画では <c>null</c>。
	/// </summary>
	public double? ResumeTime {
		get;
		set;
	}
}