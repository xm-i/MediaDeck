using GenJsonConfig.Attributes;
using MediaDeck.Composition.Constants;
using MediaDeck.Composition.Interfaces.Files;

namespace MediaDeck.Composition.Stores.State.Model;

/// <summary>
/// アプリケーション全体で共有される状態（Singleton）
/// </summary>
/// <param name="defaultTabState">新規タブのデフォルト状態</param>
[Inject(InjectServiceLifetime.Singleton)]
[GenerateJsonConfigDto]
public class AppStateModel(DefaultTabStateModel defaultTabState) {

	/// <summary>
	/// 新規タブのデフォルト状態
	/// </summary>
	public DefaultTabStateModel DefaultTabState {
		get;
		set;
	} = defaultTabState;

	/// <summary>
	/// スライドショーで次のファイルへ進むまでの秒数
	/// </summary>
	public ReactiveProperty<int> SlideshowIntervalSeconds {
		get;
	} = new(5);

	/// <summary>
	/// スライドショーをランダムな順番で表示するかどうか
	/// </summary>
	public ReactiveProperty<bool> SlideshowIsRandom {
		get;
	} = new(false);

	/// <summary>
	/// 動画プレイヤーの配置コンテキストごとの音量制御状態リスト
	/// </summary>
	public ObservableList<VideoPlayerAudioStateModel> VideoPlayerAudioStates {
		get;
	} = CreateDefaultVideoPlayerAudioStates();

	/// <summary>
	/// サブウィンドウの種類ごとの大きさの保存状態リスト
	/// </summary>
	public ObservableList<WindowPlacementStateModel> SubWindowPlacements {
		get;
	} = [];

	/// <summary>
	/// 検索欄で最近使った検索条件（新しい順）。すべてのタブで共有する
	/// </summary>
	public ObservableList<ISearchCondition> RecentSearchConditions {
		get;
	} = [];

	/// <summary>
	/// 指定したキーのサブウィンドウの大きさの保存状態を取得します。存在しない場合は作成して追加します。
	/// </summary>
	/// <param name="key">サブウィンドウの種類を表すキー</param>
	/// <returns>サブウィンドウの大きさの保存状態</returns>
	public WindowPlacementStateModel GetOrCreateSubWindowPlacement(string key) {
		ArgumentException.ThrowIfNullOrWhiteSpace(key);

		var placement = this.SubWindowPlacements.FirstOrDefault(x => x.Key == key);
		if (placement is null) {
			placement = new WindowPlacementStateModel(key);
			this.SubWindowPlacements.Add(placement);
		}

		return placement;
	}

	/// <summary>
	/// 指定した配置コンテキスト ID に対応する音量制御状態を取得します。存在しない場合は作成して追加します。
	/// </summary>
	/// <param name="contextId">配置コンテキスト ID</param>
	/// <param name="defaultVolume">新規作成時のデフォルト音量</param>
	/// <param name="defaultMuted">新規作成時のデフォルトミュート状態</param>
	/// <returns>音量制御状態モデル</returns>
	public VideoPlayerAudioStateModel GetOrCreateVideoPlayerAudioState(
		string contextId,
		int defaultVolume = VideoPlayerAudioStateModel.DefaultVolume,
		bool defaultMuted = false) {
		ArgumentException.ThrowIfNullOrWhiteSpace(contextId);

		var state = this.VideoPlayerAudioStates.FirstOrDefault(x => x.ContextId == contextId);
		if (state is null) {
			state = new VideoPlayerAudioStateModel(contextId, defaultVolume, defaultMuted);
			this.VideoPlayerAudioStates.Add(state);
		} else {
			state.Volume.Value = VideoPlayerAudioStateModel.NormalizeVolume(state.Volume.Value);
		}

		return state;
	}

	/// <summary>
	/// 既定の動画プレイヤー音量制御状態リストを生成します。
	/// </summary>
	/// <returns>既定の状態リスト</returns>
	private static ObservableList<VideoPlayerAudioStateModel> CreateDefaultVideoPlayerAudioStates() {
		return [
			new(VideoPlayerContextIds.DetailViewer),
			new(VideoPlayerContextIds.ThumbnailPicker),
		];
	}
}