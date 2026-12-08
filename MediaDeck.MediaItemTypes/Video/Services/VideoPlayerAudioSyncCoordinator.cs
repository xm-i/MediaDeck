using MediaDeck.Common.Base;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Stores.State.Model;

namespace MediaDeck.MediaItemTypes.Video.Services;

/// <summary>
/// 動画プレイヤーの UI・プレイヤー実体・永続化状態モデル間の音量およびミュート状態の双方向同期を制御するコーディネーター。
/// </summary>
public sealed class VideoPlayerAudioSyncCoordinator : DisposableBase {
	private readonly Action<int, bool> _applyToPlayer;
	private readonly Action<int, bool> _onDisplayValuesChanged;
	private readonly Action<Action>? _dispatchToUiThread;
	private readonly SerialDisposable _stateSubscription;
	private VideoPlayerAudioStateModel? _audioState;
	private int _volume = VideoPlayerAudioStateModel.DefaultVolume;
	private bool _isMuted;
	private bool _isActive;
	private bool _hasPlayer;
	private bool _isSyncing;

	/// <summary>
	/// 現在の音量（0〜100）を取得します。
	/// </summary>
	public int Volume {
		get {
			return this._volume;
		}
	}

	/// <summary>
	/// 現在ミュート中かどうかを取得します。
	/// </summary>
	public bool IsMuted {
		get {
			return this._isMuted;
		}
	}

	/// <summary>
	/// <see cref="VideoPlayerAudioSyncCoordinator"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="applyToPlayer">プレイヤー実体へ音量とミュート状態を適用するデリゲート。</param>
	/// <param name="onDisplayValuesChanged">表示用プロパティ（音量・ミュート状態）の更新を通知するデリゲート。</param>
	/// <param name="dispatchToUiThread">外部状態変更通知を UI スレッドへディスパッチするデリゲート（省略可）。</param>
	public VideoPlayerAudioSyncCoordinator(
		Action<int, bool> applyToPlayer,
		Action<int, bool> onDisplayValuesChanged,
		Action<Action>? dispatchToUiThread = null) {
		ArgumentNullException.ThrowIfNull(applyToPlayer);
		ArgumentNullException.ThrowIfNull(onDisplayValuesChanged);

		this._applyToPlayer = applyToPlayer;
		this._onDisplayValuesChanged = onDisplayValuesChanged;
		this._dispatchToUiThread = dispatchToUiThread;
		this._stateSubscription = new SerialDisposable().AddTo(this.CompositeDisposable);
	}

	/// <summary>
	/// 同期対象となる音量制御状態モデルを設定します。
	/// </summary>
	/// <param name="audioState">音量制御状態モデル。null の場合は現在のローカル値を維持したまま購読のみ解除します。</param>
	public void SetAudioState(VideoPlayerAudioStateModel? audioState) {
		if (this.DisposeState != DisposeState.NotDisposed || ReferenceEquals(this._audioState, audioState)) {
			return;
		}

		this._audioState = audioState;
		this._stateSubscription.Disposable = null;

		if (audioState is null) {
			return;
		}

		var normalized = this.NormalizeStateVolume(audioState);
		this.ApplyValuesToLocalAndPlayer(normalized, audioState.IsMuted.Value);

		if (this._isActive) {
			this.SubscribeAudioState(audioState);
		}
	}

	/// <summary>
	/// 状態モデルの変更購読を有効化し、設定済みの状態モデルの最新値を同期します。
	/// </summary>
	public void Activate() {
		if (this.DisposeState != DisposeState.NotDisposed || this._isActive) {
			return;
		}

		this._isActive = true;

		if (this._audioState is { } state) {
			var normalized = this.NormalizeStateVolume(state);
			this.ApplyValuesToLocalAndPlayer(normalized, state.IsMuted.Value);
			this.SubscribeAudioState(state);
		}
	}

	/// <summary>
	/// 状態モデルの変更購読を解除し、状態モデルからの強参照を切り離します。
	/// </summary>
	public void Deactivate() {
		this._isActive = false;
		this._stateSubscription.Disposable = null;
	}

	/// <summary>
	/// プレイヤー実体がアタッチされたことを通知し、保持している音量およびミュート状態を即座に適用します。
	/// </summary>
	public void AttachPlayer() {
		if (this.DisposeState != DisposeState.NotDisposed) {
			return;
		}

		this._hasPlayer = true;

		if (this._audioState is { } state) {
			var volume = VideoPlayerAudioStateModel.NormalizeVolume(state.Volume.Value);
			this.ApplyValuesToLocalAndPlayer(volume, state.IsMuted.Value);
		} else {
			this._isSyncing = true;
			try {
				this._applyToPlayer(this._volume, this._isMuted);
			} finally {
				this._isSyncing = false;
			}
		}
	}

	/// <summary>
	/// プレイヤー実体がデタッチされたことを通知します。
	/// </summary>
	public void DetachPlayer() {
		this._hasPlayer = false;
	}

	/// <summary>
	/// UI 操作（スライダー等）による音量変更を適用し、プレイヤーおよび状態モデルへ反映します。
	/// </summary>
	/// <param name="volume">変更後の音量値。</param>
	public void SetVolumeFromUi(int volume) {
		if (this.DisposeState != DisposeState.NotDisposed || this._isSyncing) {
			return;
		}

		var normalized = VideoPlayerAudioStateModel.NormalizeVolume(volume);
		if (normalized == this._volume) {
			return;
		}

		// Flyleaf の set_Volume 仕様に合わせ、0 でミュート ON・0 より大きい値でミュート解除する
		var targetMuted = normalized == VideoPlayerAudioStateModel.MinVolume;

		this._isSyncing = true;
		try {
			this._volume = normalized;
			this._isMuted = targetMuted;

			if (this._hasPlayer) {
				this._applyToPlayer(normalized, targetMuted);
			}

			this.WriteToAudioState(normalized, targetMuted);
		} finally {
			this._isSyncing = false;
		}

		this._onDisplayValuesChanged(normalized, targetMuted);
	}

	/// <summary>
	/// UI 操作によるミュート状態変更を適用し、プレイヤーおよび状態モデルへ反映します。
	/// </summary>
	/// <param name="isMuted">変更後のミュート状態。</param>
	public void SetMuteFromUi(bool isMuted) {
		if (this.DisposeState != DisposeState.NotDisposed || this._isSyncing || isMuted == this._isMuted) {
			return;
		}

		this._isSyncing = true;
		try {
			this._isMuted = isMuted;

			if (this._hasPlayer) {
				this._applyToPlayer(this._volume, isMuted);
			}

			this.WriteToAudioState(this._volume, isMuted);
		} finally {
			this._isSyncing = false;
		}

		this._onDisplayValuesChanged(this._volume, isMuted);
	}

	/// <summary>
	/// プレイヤー実体側（キー操作等）での音量・ミュート変更通知を処理し、状態モデルおよび表示値へ反映します。
	/// </summary>
	/// <param name="playerVolume">プレイヤー側の現在音量。</param>
	/// <param name="playerMuted">プレイヤー側の現在ミュート状態。</param>
	public void HandlePlayerAudioChanged(int playerVolume, bool playerMuted) {
		if (this.DisposeState != DisposeState.NotDisposed || this._isSyncing || !this._hasPlayer) {
			return;
		}

		var normalized = VideoPlayerAudioStateModel.NormalizeVolume(playerVolume);
		var needsPlayerClamp = playerVolume != normalized;
		var changed = this._volume != normalized || this._isMuted != playerMuted;

		if (!changed && !needsPlayerClamp) {
			return;
		}

		this._isSyncing = true;
		try {
			this._volume = normalized;
			this._isMuted = playerMuted;

			if (needsPlayerClamp) {
				this._applyToPlayer(normalized, playerMuted);
			}

			if (changed) {
				this.WriteToAudioState(normalized, playerMuted);
			}
		} finally {
			this._isSyncing = false;
		}

		if (changed) {
			this._onDisplayValuesChanged(normalized, playerMuted);
		}
	}

	/// <summary>
	/// 状態モデルの音量を許容範囲に正規化し、必要に応じて状態モデル自体を更新します。
	/// </summary>
	/// <param name="state">対象の状態モデル。</param>
	/// <returns>正規化後の音量。</returns>
	private int NormalizeStateVolume(VideoPlayerAudioStateModel state) {
		var normalized = VideoPlayerAudioStateModel.NormalizeVolume(state.Volume.Value);
		if (state.Volume.Value != normalized) {
			this._isSyncing = true;
			try {
				state.Volume.Value = normalized;
			} finally {
				this._isSyncing = false;
			}
		}
		return normalized;
	}

	/// <summary>
	/// ローカル値およびプレイヤー実体へ音量・ミュート状態を適用し、変化があれば通知します。
	/// </summary>
	/// <param name="volume">適用する音量。</param>
	/// <param name="isMuted">適用するミュート状態。</param>
	private void ApplyValuesToLocalAndPlayer(int volume, bool isMuted) {
		var changed = this._volume != volume || this._isMuted != isMuted;

		this._isSyncing = true;
		try {
			this._volume = volume;
			this._isMuted = isMuted;

			if (this._hasPlayer) {
				this._applyToPlayer(volume, isMuted);
			}
		} finally {
			this._isSyncing = false;
		}

		if (changed) {
			this._onDisplayValuesChanged(volume, isMuted);
		}
	}

	/// <summary>
	/// 設定済みの状態モデルへ音量とミュート状態を書き込みます。
	/// 他インスタンスへの通知時に中間不整合が見えないよう更新順序を制御します。
	/// </summary>
	/// <param name="volume">書き込む音量。</param>
	/// <param name="isMuted">書き込むミュート状態。</param>
	private void WriteToAudioState(int volume, bool isMuted) {
		if (this._audioState is not { } state) {
			return;
		}

		if (!isMuted) {
			state.IsMuted.Value = false;
			state.Volume.Value = volume;
		} else {
			state.Volume.Value = volume;
			state.IsMuted.Value = true;
		}
	}

	/// <summary>
	/// 状態モデルのプロパティ変更を購読します。
	/// </summary>
	/// <param name="state">購読対象の状態モデル。</param>
	private void SubscribeAudioState(VideoPlayerAudioStateModel state) {
		var cd = new CompositeDisposable();
		state.Volume.Skip(1).Subscribe(_ => this.Dispatch(() => this.HandleExternalStateChanged(state))).AddTo(cd);
		state.IsMuted.Skip(1).Subscribe(_ => this.Dispatch(() => this.HandleExternalStateChanged(state))).AddTo(cd);
		this._stateSubscription.Disposable = cd;
	}

	/// <summary>
	/// 状態モデル側で発生した変更（別コンテキスト共有インスタンスからの更新等）を取り込みます。
	/// </summary>
	/// <param name="state">変更元の状態モデル。</param>
	private void HandleExternalStateChanged(VideoPlayerAudioStateModel state) {
		if (this.DisposeState != DisposeState.NotDisposed || this._isSyncing || !this._isActive || !ReferenceEquals(this._audioState, state)) {
			return;
		}

		var volume = VideoPlayerAudioStateModel.NormalizeVolume(state.Volume.Value);
		var isMuted = state.IsMuted.Value;

		if (volume == this._volume && isMuted == this._isMuted) {
			return;
		}

		this.ApplyValuesToLocalAndPlayer(volume, isMuted);
	}

	/// <summary>
	/// 指定されたアクションを適切なスレッド上で実行します。
	/// </summary>
	/// <param name="action">実行するアクション。</param>
	private void Dispatch(Action action) {
		if (this._dispatchToUiThread != null) {
			this._dispatchToUiThread(action);
		} else {
			action();
		}
	}

	/// <inheritdoc />
	protected override void Dispose(bool disposing) {
		if (disposing) {
			this._isActive = false;
			this._hasPlayer = false;
			this._audioState = null;
		}

		base.Dispose(disposing);
	}
}