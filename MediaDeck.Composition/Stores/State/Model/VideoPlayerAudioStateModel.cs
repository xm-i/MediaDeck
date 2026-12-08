using GenJsonConfig.Attributes;

namespace MediaDeck.Composition.Stores.State.Model;

/// <summary>
/// 動画プレイヤーの配置場所（コンテキスト）ごとの音量制御状態モデル
/// </summary>
[Inject(InjectServiceLifetime.Transient)]
[GenerateJsonConfigDto]
public class VideoPlayerAudioStateModel {
	/// <summary>音量の最小値</summary>
	public const int MinVolume = 0;

	/// <summary>音量の最大値</summary>
	public const int MaxVolume = 100;

	/// <summary>音量の初期値</summary>
	public const int DefaultVolume = 100;

	/// <summary>
	/// 配置コンテキスト ID（<see cref="MediaDeck.Composition.Constants.VideoPlayerContextIds"/> 定数に対応）
	/// </summary>
	public string ContextId {
		get;
		set;
	} = string.Empty;

	/// <summary>
	/// 音量（0〜100）
	/// </summary>
	public ReactiveProperty<int> Volume {
		get;
	} = new(DefaultVolume);

	/// <summary>
	/// ミュート状態
	/// </summary>
	public ReactiveProperty<bool> IsMuted {
		get;
	} = new(false);

	/// <summary>
	/// <see cref="VideoPlayerAudioStateModel"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	public VideoPlayerAudioStateModel() {
	}

	/// <summary>
	/// <see cref="VideoPlayerAudioStateModel"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="contextId">配置コンテキスト ID</param>
	/// <param name="volume">初期音量</param>
	/// <param name="isMuted">初期ミュート状態</param>
	public VideoPlayerAudioStateModel(string contextId, int volume = DefaultVolume, bool isMuted = false) {
		this.ContextId = contextId;
		this.Volume.Value = NormalizeVolume(volume);
		this.IsMuted.Value = isMuted;
	}

	/// <summary>
	/// 音量値を許容範囲（<see cref="MinVolume"/> 〜 <see cref="MaxVolume"/>）に正規化します。
	/// </summary>
	/// <param name="volume">正規化対象の音量値</param>
	/// <returns>許容範囲内にクランプされた音量値</returns>
	public static int NormalizeVolume(int volume) {
		return Math.Clamp(volume, MinVolume, MaxVolume);
	}
}