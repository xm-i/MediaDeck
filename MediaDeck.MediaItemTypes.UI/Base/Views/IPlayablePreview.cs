namespace MediaDeck.MediaItemTypes.UI.Base.Views;

/// <summary>
/// 最後まで再生すると終わるプレビュー（動画）が実装するインターフェース。
/// 詳細ビューアと内部ビューアが、「再生が終わったとき」の設定（閉じる・次の動画を再生するなど）に従うために使います。
/// </summary>
public interface IPlayablePreview {
	/// <summary>
	/// 表示中のアイテムの再生が終わったときに、UI スレッドで発生します。繰り返し再生している間は発生しません。
	/// </summary>
	public event EventHandler? PlaybackEnded;

	/// <summary>
	/// 表示中のアイテムを開けず、再生できなかったときに、UI スレッドで発生します。
	/// </summary>
	public event EventHandler? PlaybackFailed;

	/// <summary>
	/// 表示中のアイテムの再生を始めます。最後まで再生したあとの場合は、最初から再生します。すでに再生している場合は何もしません。
	/// </summary>
	public void Play();

	/// <summary>
	/// 表示中のアイテムの再生と一時停止を切り替えます。
	/// </summary>
	public void TogglePlayPause();

	/// <summary>
	/// 音を消す・戻すを切り替えます。
	/// </summary>
	public void ToggleMute();
}