using MediaDeck.MediaItemTypes.Video.Utils;

namespace MediaDeck.MediaItemTypes.Video.Services;

/// <summary>
/// 動画プレイヤーのメディア読み込み状態を表します。
/// </summary>
public enum VideoPlayerLoadState {
	/// <summary>
	/// 対象メディアが設定されていないアイドル状態。
	/// </summary>
	Idle,

	/// <summary>
	/// 再生対象パスは設定済みだが、再生・操作時まで実オープンを遅延している待機状態。
	/// </summary>
	Standby,

	/// <summary>
	/// 非同期でメディアを開いている途中。
	/// </summary>
	Opening,

	/// <summary>
	/// メディアが開かれ、プレイヤーで再生・シーク可能な状態。
	/// </summary>
	Opened,
}

/// <summary>
/// 非同期オープン完了後に実行すべき後処理アクションの種類を表します。
/// </summary>
public enum VideoPostOpenActionKind {
	/// <summary>
	/// 追加アクションなし。
	/// </summary>
	None,

	/// <summary>
	/// 再生を開始する。
	/// </summary>
	Play,

	/// <summary>
	/// 一時停止状態で待機する。
	/// </summary>
	Pause,

	/// <summary>
	/// 指定位置へシークして一時停止する。
	/// </summary>
	Seek,

	/// <summary>
	/// 指定位置へシークして再生を開始する。
	/// </summary>
	SeekAndPlay,

	/// <summary>
	/// 1 コマ進めて一時停止する。
	/// </summary>
	StepFrameForward,

	/// <summary>
	/// 1 コマ戻して一時停止する。
	/// </summary>
	StepFrameBackward,
}

/// <summary>
/// プレイヤーに対して発行する非同期オープン要求を表します。
/// </summary>
/// <param name="Version">要求の世代番号。</param>
/// <param name="FilePath">開く動画ファイルパス。</param>
/// <param name="AutoPlay">オープン時に自動再生するかどうか。</param>
public readonly record struct VideoOpenRequest(long Version, string FilePath, bool AutoPlay);

/// <summary>
/// 非同期オープン完了後に実行するコマンドを表します。
/// </summary>
/// <param name="Kind">後処理アクションの種類。</param>
/// <param name="TargetTicks">シーク先の再生位置（Ticks）。</param>
public readonly record struct VideoPostOpenCommand(VideoPostOpenActionKind Kind, long? TargetTicks);

/// <summary>
/// 動画プレイヤーの遅延オープン・非同期オープン・世代管理によるキャンセルと完了後アクションを制御するコーディネーター。
/// </summary>
public sealed class VideoPlayerOpenCoordinator {
	private VideoPostOpenActionKind _postOpenAction;
	private long? _postOpenTargetTicks;

	/// <summary>
	/// 現在の読み込み状態を取得します。
	/// </summary>
	public VideoPlayerLoadState State {
		get;
		private set;
	}

	/// <summary>
	/// オープン・停止要求の現在の世代番号を取得します。
	/// </summary>
	public long CurrentVersion {
		get;
		private set;
	}

	/// <summary>
	/// 現在の対象動画ファイルパスを取得します。
	/// </summary>
	public string? FilePath {
		get;
		private set;
	}

	/// <summary>
	/// 遅延待機中に UI へ表示する総再生時間（Ticks）を取得します。
	/// </summary>
	public long DeferredDurationTicks {
		get;
		private set;
	}

	/// <summary>
	/// 遅延待機中またはオープン中に UI へ表示する再生位置（Ticks）を取得します。
	/// </summary>
	public long DeferredCurTimeTicks {
		get;
		private set;
	}

	/// <summary>
	/// 現在のオープン完了後に自動再生が要求されているかどうかを取得します。
	/// </summary>
	public bool AutoPlayRequested {
		get;
		private set;
	}

	/// <summary>
	/// 実オープン前（待機中またはオープン中）で操作を受け付けられる対象メディアがあるかどうかを取得します。
	/// </summary>
	public bool HasDeferredMedia {
		get {
			return this.State is VideoPlayerLoadState.Standby or VideoPlayerLoadState.Opening
				&& !string.IsNullOrEmpty(this.FilePath);
		}
	}

	/// <summary>
	/// 再生開始を目的としてオープン処理を実行中かどうかを取得します。
	/// </summary>
	public bool IsOpeningForPlayback {
		get {
			return this.State == VideoPlayerLoadState.Opening && this.AutoPlayRequested;
		}
	}

	/// <summary>
	/// 再生・操作が行われるまで実オープンを保留する待機状態を設定します。
	/// </summary>
	/// <param name="filePath">対象の動画ファイルパス。null または空の場合はアイドル状態にします。</param>
	/// <param name="knownDuration">DB 等から既知の動画の長さ（不明時は null）。</param>
	/// <param name="startPosition">最初の再生を始める位置（先頭から始める場合は null）。待機中の再生位置としても表示します。</param>
	/// <returns>更新後の世代番号。</returns>
	public long PrepareDeferred(string? filePath, TimeSpan? knownDuration = null, TimeSpan? startPosition = null) {
		this.CurrentVersion++;
		this._postOpenAction = VideoPostOpenActionKind.None;
		this._postOpenTargetTicks = null;
		this.AutoPlayRequested = false;
		this.DeferredCurTimeTicks = 0;

		if (string.IsNullOrEmpty(filePath)) {
			this.State = VideoPlayerLoadState.Idle;
			this.FilePath = null;
			this.DeferredDurationTicks = 0;
		} else {
			this.State = VideoPlayerLoadState.Standby;
			this.FilePath = filePath;
			this.DeferredDurationTicks = knownDuration is { TotalSeconds: > 0 } d ? d.Ticks : 0;
			this.DeferredCurTimeTicks = this.ClampToKnownDuration(startPosition?.Ticks ?? 0);
		}

		return this.CurrentVersion;
	}

	/// <summary>
	/// 指定された動画ファイルの非同期オープンを開始するためのリクエストを生成します。
	/// </summary>
	/// <param name="filePath">対象の動画ファイルパス。</param>
	/// <param name="autoPlay">オープン後に自動再生するかどうか。</param>
	/// <param name="postAction">オープン完了後に実行するアクション。</param>
	/// <param name="targetTicks">シーク先の位置（Ticks）。</param>
	/// <returns>発行すべきオープン要求。パスが空の場合は停止処理を行い null。</returns>
	public VideoOpenRequest? BeginOpen(
		string? filePath,
		bool autoPlay,
		VideoPostOpenActionKind postAction = VideoPostOpenActionKind.None,
		long? targetTicks = null) {
		if (string.IsNullOrEmpty(filePath)) {
			this.Stop();
			return null;
		}

		this.CurrentVersion++;
		if (!string.Equals(this.FilePath, filePath, StringComparison.OrdinalIgnoreCase)) {
			this.DeferredDurationTicks = 0;
			this.DeferredCurTimeTicks = 0;
		}

		this.FilePath = filePath;
		this.State = VideoPlayerLoadState.Opening;
		this.AutoPlayRequested = autoPlay;
		this._postOpenAction = postAction;
		this._postOpenTargetTicks = targetTicks;
		if (targetTicks.HasValue) {
			this.DeferredCurTimeTicks = Math.Max(0, targetTicks.Value);
		}

		return new VideoOpenRequest(this.CurrentVersion, filePath, autoPlay);
	}

	/// <summary>
	/// 待機中またはオープン中の再生/一時停止トグル要求を処理します。
	/// 待機中の再生位置が先頭でない場合（続きから再生する場合など）は、その位置から再生します。
	/// </summary>
	/// <returns>新規にオープンを開始する必要がある場合は要求、オープン中で意図のみ切り替えた場合は null。</returns>
	public VideoOpenRequest? RequestPlayToggle() {
		if (this.State == VideoPlayerLoadState.Standby && !string.IsNullOrEmpty(this.FilePath)) {
			return this.DeferredCurTimeTicks > 0
				? this.RequestPlayFrom(this.DeferredCurTimeTicks)
				: this.BeginOpen(this.FilePath, autoPlay: true, postAction: VideoPostOpenActionKind.Play);
		}

		if (this.State == VideoPlayerLoadState.Opening) {
			this.AutoPlayRequested = !this.AutoPlayRequested;
			// 開始位置が決まっているときは、切り替えても先頭に戻らないようにする
			this._postOpenAction = (this.AutoPlayRequested, this._postOpenTargetTicks.HasValue) switch {
				(true, true) => VideoPostOpenActionKind.SeekAndPlay,
				(true, false) => VideoPostOpenActionKind.Play,
				(false, true) => VideoPostOpenActionKind.Seek,
				(false, false) => VideoPostOpenActionKind.Pause,
			};
			return null;
		}

		return null;
	}

	/// <summary>
	/// 待機中またはオープン中のシーク要求を処理します。
	/// </summary>
	/// <param name="targetTicks">シーク先の再生位置（Ticks）。</param>
	/// <returns>新規にオープンを開始する必要がある場合は要求、オープン中で目標位置のみ更新した場合は null。</returns>
	public VideoOpenRequest? RequestSeek(long targetTicks) {
		var clamped = this.ClampToKnownDuration(targetTicks);
		this.DeferredCurTimeTicks = clamped;

		if (this.State == VideoPlayerLoadState.Standby && !string.IsNullOrEmpty(this.FilePath)) {
			return this.BeginOpen(this.FilePath, autoPlay: false, postAction: VideoPostOpenActionKind.Seek, targetTicks: clamped);
		}

		if (this.State == VideoPlayerLoadState.Opening) {
			this.AutoPlayRequested = false;
			this._postOpenAction = VideoPostOpenActionKind.Seek;
			this._postOpenTargetTicks = clamped;
			return null;
		}

		return null;
	}

	/// <summary>
	/// 待機中またはオープン中に、指定位置から再生を始める要求を処理します。
	/// 開いた直後に先頭から再生が始まらないよう、プレイヤーへの自動再生は指定せず、開き終えてからシークして再生します。
	/// </summary>
	/// <param name="targetTicks">再生を始める位置（Ticks）。</param>
	/// <returns>新規にオープンを開始する必要がある場合は要求、オープン中で目標のみ更新した場合や、対象がない・開き終えている場合は null。</returns>
	public VideoOpenRequest? RequestPlayFrom(long targetTicks) {
		var clamped = this.ClampToKnownDuration(targetTicks);

		if (this.State == VideoPlayerLoadState.Standby && !string.IsNullOrEmpty(this.FilePath)) {
			var request = this.BeginOpen(this.FilePath, autoPlay: true, postAction: VideoPostOpenActionKind.SeekAndPlay, targetTicks: clamped);
			if (request is not { } r) {
				return null;
			}
			return r with {
				AutoPlay = false
			};
		}

		if (this.State == VideoPlayerLoadState.Opening) {
			this.DeferredCurTimeTicks = clamped;
			this.AutoPlayRequested = true;
			this._postOpenAction = VideoPostOpenActionKind.SeekAndPlay;
			this._postOpenTargetTicks = clamped;
			return null;
		}

		return null;
	}

	/// <summary>
	/// 待機中またはオープン中のスキップ要求を処理します。
	/// </summary>
	/// <param name="delta">進める・戻す時間。</param>
	/// <returns>新規にオープンを開始する必要がある場合は要求、それ以外は null。</returns>
	public VideoOpenRequest? RequestSkipBy(TimeSpan delta) {
		return this.RequestSeek(this.DeferredCurTimeTicks + delta.Ticks);
	}

	/// <summary>
	/// 待機中またはオープン中のコマ送り・コマ戻し要求を処理します。
	/// </summary>
	/// <param name="forward">進める場合は <c>true</c>、戻す場合は <c>false</c>。</param>
	/// <returns>新規にオープンを開始する必要がある場合は要求、それ以外は null。</returns>
	public VideoOpenRequest? RequestStepFrame(bool forward) {
		var action = forward ? VideoPostOpenActionKind.StepFrameForward : VideoPostOpenActionKind.StepFrameBackward;
		if (this.State == VideoPlayerLoadState.Standby && !string.IsNullOrEmpty(this.FilePath)) {
			return this.BeginOpen(this.FilePath, autoPlay: false, postAction: action);
		}

		if (this.State == VideoPlayerLoadState.Opening) {
			this.AutoPlayRequested = false;
			this._postOpenAction = action;
			this._postOpenTargetTicks = null;
			return null;
		}

		return null;
	}

	/// <summary>
	/// 非同期オープンの完了イベントを検証し、現在の要求に対する正当な完了であれば状態を <see cref="VideoPlayerLoadState.Opened"/> へ遷移させます。
	/// </summary>
	/// <param name="version">完了した要求の世代番号。</param>
	/// <param name="completedUrl">完了イベントで報告された URL。</param>
	/// <param name="success">オープンに成功したかどうか。</param>
	/// <param name="postCommand">実行すべき後処理コマンド。</param>
	/// <returns>正当な成功完了として受け入れた場合は <c>true</c>。</returns>
	public bool TryCompleteOpen(long version, string? completedUrl, bool success, out VideoPostOpenCommand postCommand) {
		if (version != this.CurrentVersion || this.State != VideoPlayerLoadState.Opening) {
			postCommand = default;
			return false;
		}

		if (!string.IsNullOrEmpty(completedUrl)
			&& !string.IsNullOrEmpty(this.FilePath)
			&& !string.Equals(completedUrl, this.FilePath, StringComparison.OrdinalIgnoreCase)) {
			postCommand = default;
			return false;
		}

		if (!success) {
			this.State = !string.IsNullOrEmpty(this.FilePath) ? VideoPlayerLoadState.Standby : VideoPlayerLoadState.Idle;
			this.AutoPlayRequested = false;
			this._postOpenAction = VideoPostOpenActionKind.None;
			this._postOpenTargetTicks = null;
			postCommand = default;
			return false;
		}

		this.State = VideoPlayerLoadState.Opened;
		postCommand = new VideoPostOpenCommand(this._postOpenAction, this._postOpenTargetTicks);
		this._postOpenAction = VideoPostOpenActionKind.None;
		this._postOpenTargetTicks = null;
		return true;
	}

	/// <summary>
	/// 再生位置を 0 以上にし、動画の長さが分かっている場合は長さまでに収めます。
	/// </summary>
	/// <param name="ticks">再生位置（Ticks）。</param>
	/// <returns>範囲に収めた再生位置（Ticks）。</returns>
	private long ClampToKnownDuration(long ticks) {
		return this.DeferredDurationTicks > 0
			? VideoPlaybackHelper.ClampTime(ticks, this.DeferredDurationTicks)
			: Math.Max(0, ticks);
	}

	/// <summary>
	/// 進行中のオープン要求をキャンセルし、状態をアイドルへ戻します。
	/// </summary>
	/// <returns>更新後の世代番号。</returns>
	public long Stop() {
		this.CurrentVersion++;
		this.State = VideoPlayerLoadState.Idle;
		this.FilePath = null;
		this.DeferredDurationTicks = 0;
		this.DeferredCurTimeTicks = 0;
		this.AutoPlayRequested = false;
		this._postOpenAction = VideoPostOpenActionKind.None;
		this._postOpenTargetTicks = null;
		return this.CurrentVersion;
	}
}