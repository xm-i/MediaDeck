using MediaDeck.Composition.Constants;
using MediaDeck.Composition.Stores.State.Model;
using MediaDeck.MediaItemTypes.Video.Services;
using Shouldly;

namespace MediaDeck.Core.Tests.Services;

/// <summary>
/// <see cref="VideoPlayerAudioSyncCoordinator"/> のテストクラス。
/// </summary>
public class VideoPlayerAudioSyncCoordinatorTests {
	/// <summary>
	/// Flyleaf の <c>Audio.Volume</c> 代入時副作用（0 で Mute=true、&gt;0 で Mute=false）を模倣するテスト用プレイヤー。
	/// </summary>
	private sealed class FakeFlyleafPlayer {
		public int Volume {
			get;
			private set;
		} = 100;

		public bool IsMuted {
			get;
			private set;
		}

		public List<(int Volume, bool IsMuted)> AppliedCalls {
			get;
		} = [];

		public void ApplyFromCoordinator(int volume, bool isMuted) {
			// Flyleaf と同様に、まず Volume 設定時の自動ミュート変更を再現し、その後に明示的なミュート設定を行う
			this.Volume = volume;
			if (volume == 0) {
				this.IsMuted = true;
			} else if (this.IsMuted) {
				this.IsMuted = false;
			}

			this.IsMuted = isMuted;
			this.AppliedCalls.Add((this.Volume, this.IsMuted));
		}

		public void SimulateExternalPlayerAudioChange(VideoPlayerAudioSyncCoordinator coordinator, int volume, bool isMuted) {
			this.Volume = volume;
			this.IsMuted = isMuted;
			coordinator.HandlePlayerAudioChanged(volume, isMuted);
		}
	}

	/// <summary>
	/// 初期状態の音量およびミュート状態（音量 60 + ミュート ON）が、擬似 Flyleaf の副作用込みでも正しく維持・復元されることを確認します。
	/// </summary>
	[Fact]
	public void AttachPlayer_WithMutedNonZeroVolume_AppliesVolumeBeforeMuteAndPreservesMute() {
		var state = new VideoPlayerAudioStateModel(VideoPlayerContextIds.DetailViewer, volume: 60, isMuted: true);
		var fakePlayer = new FakeFlyleafPlayer();
		var displayNotifications = new List<(int Volume, bool IsMuted)>();

		using var coordinator = new VideoPlayerAudioSyncCoordinator(
			fakePlayer.ApplyFromCoordinator,
			(v, m) => displayNotifications.Add((v, m)));

		coordinator.SetAudioState(state);
		coordinator.Activate();
		coordinator.AttachPlayer();

		coordinator.Volume.ShouldBe(60);
		coordinator.IsMuted.ShouldBeTrue();
		fakePlayer.Volume.ShouldBe(60);
		fakePlayer.IsMuted.ShouldBeTrue();
		fakePlayer.AppliedCalls.Count.ShouldBe(1);
		displayNotifications.Last().ShouldBe((60, true));
	}

	/// <summary>
	/// UI 操作による音量変更が範囲クランプ・0 時ミュート ON・非 0 時ミュート解除を伴って状態モデルとプレイヤーへ反映されることを確認します。
	/// </summary>
	[Fact]
	public void SetVolumeFromUi_UpdatesPlayerAndStateAndHandlesZeroAndClamp() {
		var state = new VideoPlayerAudioStateModel(VideoPlayerContextIds.DetailViewer, volume: 50, isMuted: true);
		var fakePlayer = new FakeFlyleafPlayer();
		var displayNotifications = new List<(int Volume, bool IsMuted)>();

		using var coordinator = new VideoPlayerAudioSyncCoordinator(
			fakePlayer.ApplyFromCoordinator,
			(v, m) => displayNotifications.Add((v, m)));

		coordinator.SetAudioState(state);
		coordinator.Activate();
		coordinator.AttachPlayer();

		// ミュート中に音量を 75 に動かすとミュートが解除される
		coordinator.SetVolumeFromUi(75);
		coordinator.Volume.ShouldBe(75);
		coordinator.IsMuted.ShouldBeFalse();
		state.Volume.Value.ShouldBe(75);
		state.IsMuted.Value.ShouldBeFalse();
		fakePlayer.Volume.ShouldBe(75);
		fakePlayer.IsMuted.ShouldBeFalse();

		// 0 に動かすとミュート ON になる
		coordinator.SetVolumeFromUi(0);
		coordinator.Volume.ShouldBe(0);
		coordinator.IsMuted.ShouldBeTrue();
		state.Volume.Value.ShouldBe(0);
		state.IsMuted.Value.ShouldBeTrue();
		fakePlayer.Volume.ShouldBe(0);
		fakePlayer.IsMuted.ShouldBeTrue();

		// 範囲外の値は 0〜100 にクランプされる
		coordinator.SetVolumeFromUi(150);
		coordinator.Volume.ShouldBe(100);
		coordinator.IsMuted.ShouldBeFalse();
		state.Volume.Value.ShouldBe(100);
		state.IsMuted.Value.ShouldBeFalse();

		coordinator.SetVolumeFromUi(-20);
		coordinator.Volume.ShouldBe(0);
		coordinator.IsMuted.ShouldBeTrue();
		state.Volume.Value.ShouldBe(0);
		state.IsMuted.Value.ShouldBeTrue();
	}

	/// <summary>
	/// ミュート中に現在と同じ音量が UI から再設定されてもミュート状態が誤って解除されないことを確認します。
	/// </summary>
	[Fact]
	public void SetVolumeFromUi_WhenSameVolumeDuringMute_DoesNotUnmute() {
		var state = new VideoPlayerAudioStateModel(VideoPlayerContextIds.DetailViewer, volume: 65, isMuted: true);
		var fakePlayer = new FakeFlyleafPlayer();
		var displayNotifications = new List<(int Volume, bool IsMuted)>();

		using var coordinator = new VideoPlayerAudioSyncCoordinator(
			fakePlayer.ApplyFromCoordinator,
			(v, m) => displayNotifications.Add((v, m)));

		coordinator.SetAudioState(state);
		coordinator.Activate();
		coordinator.AttachPlayer();
		fakePlayer.AppliedCalls.Clear();
		displayNotifications.Clear();

		coordinator.SetVolumeFromUi(65);

		coordinator.Volume.ShouldBe(65);
		coordinator.IsMuted.ShouldBeTrue();
		state.IsMuted.Value.ShouldBeTrue();
		fakePlayer.IsMuted.ShouldBeTrue();
		fakePlayer.AppliedCalls.ShouldBeEmpty();
		displayNotifications.ShouldBeEmpty();
	}

	/// <summary>
	/// プレイヤー側からの音量・ミュート変更通知（100 超えのクランプ書き戻しを含む）が状態モデルおよび表示値へ反映されることを確認します。
	/// </summary>
	[Fact]
	public void HandlePlayerAudioChanged_SyncsToStateAndClampsOverMaxVolume() {
		var state = new VideoPlayerAudioStateModel(VideoPlayerContextIds.DetailViewer, volume: 80, isMuted: false);
		var fakePlayer = new FakeFlyleafPlayer();
		var displayNotifications = new List<(int Volume, bool IsMuted)>();

		using var coordinator = new VideoPlayerAudioSyncCoordinator(
			fakePlayer.ApplyFromCoordinator,
			(v, m) => displayNotifications.Add((v, m)));

		coordinator.SetAudioState(state);
		coordinator.Activate();
		coordinator.AttachPlayer();
		fakePlayer.AppliedCalls.Clear();
		displayNotifications.Clear();

		// プレイヤー側でミュート切替
		fakePlayer.SimulateExternalPlayerAudioChange(coordinator, 80, true);
		coordinator.Volume.ShouldBe(80);
		coordinator.IsMuted.ShouldBeTrue();
		state.Volume.Value.ShouldBe(80);
		state.IsMuted.Value.ShouldBeTrue();
		displayNotifications.ShouldBe([(80, true)]);

		// プレイヤー側で音量変更（100 超えは 100 にクランプしてプレイヤーへも書き戻す）
		fakePlayer.SimulateExternalPlayerAudioChange(coordinator, 120, false);
		coordinator.Volume.ShouldBe(100);
		coordinator.IsMuted.ShouldBeFalse();
		state.Volume.Value.ShouldBe(100);
		state.IsMuted.Value.ShouldBeFalse();
		fakePlayer.Volume.ShouldBe(100);
		fakePlayer.IsMuted.ShouldBeFalse();
		fakePlayer.AppliedCalls.Count.ShouldBe(1);
		displayNotifications.Last().ShouldBe((100, false));
	}

	/// <summary>
	/// 同一の状態モデルを共有する複数コーディネーター間で変更がリアルタイム同期され、無限ループが発生しないことを確認します。
	/// </summary>
	[Fact]
	public void TwoCoordinatorsSharingSameState_SyncRealtimeWithoutInfiniteLoop() {
		var sharedState = new VideoPlayerAudioStateModel(VideoPlayerContextIds.DetailViewer, volume: 80, isMuted: false);
		var player1 = new FakeFlyleafPlayer();
		var player2 = new FakeFlyleafPlayer();
		var notifyCount1 = 0;
		var notifyCount2 = 0;

		using var coordinator1 = new VideoPlayerAudioSyncCoordinator(
			player1.ApplyFromCoordinator,
			(_, _) => notifyCount1++);
		using var coordinator2 = new VideoPlayerAudioSyncCoordinator(
			player2.ApplyFromCoordinator,
			(_, _) => notifyCount2++);

		coordinator1.SetAudioState(sharedState);
		coordinator1.Activate();
		coordinator1.AttachPlayer();

		coordinator2.SetAudioState(sharedState);
		coordinator2.Activate();
		coordinator2.AttachPlayer();

		notifyCount1 = 0;
		notifyCount2 = 0;
		player1.AppliedCalls.Clear();
		player2.AppliedCalls.Clear();

		// coordinator1 で音量を変更すると coordinator2 へ同期される
		coordinator1.SetVolumeFromUi(35);

		coordinator2.Volume.ShouldBe(35);
		coordinator2.IsMuted.ShouldBeFalse();
		player2.Volume.ShouldBe(35);
		player2.IsMuted.ShouldBeFalse();
		notifyCount1.ShouldBe(1);
		notifyCount2.ShouldBe(1);
		player1.AppliedCalls.Count.ShouldBe(1);
		player2.AppliedCalls.Count.ShouldBe(1);

		// coordinator2 でミュートを有効にすると coordinator1 へ同期される
		coordinator2.SetMuteFromUi(true);

		coordinator1.Volume.ShouldBe(35);
		coordinator1.IsMuted.ShouldBeTrue();
		player1.Volume.ShouldBe(35);
		player1.IsMuted.ShouldBeTrue();
		notifyCount1.ShouldBe(2);
		notifyCount2.ShouldBe(2);
	}

	/// <summary>
	/// 別コンテキスト（DetailViewer と ThumbnailPicker）の状態モデルを持つコーディネーター同士が互いに干渉しないことを確認します。
	/// </summary>
	[Fact]
	public void SeparateContextStates_DoNotInterfereWithEachOther() {
		var detailState = new VideoPlayerAudioStateModel(VideoPlayerContextIds.DetailViewer, volume: 80, isMuted: false);
		var pickerState = new VideoPlayerAudioStateModel(VideoPlayerContextIds.ThumbnailPicker, volume: 30, isMuted: true);
		var detailPlayer = new FakeFlyleafPlayer();
		var pickerPlayer = new FakeFlyleafPlayer();

		using var detailCoordinator = new VideoPlayerAudioSyncCoordinator(
			detailPlayer.ApplyFromCoordinator,
			(_, _) => { });
		using var pickerCoordinator = new VideoPlayerAudioSyncCoordinator(
			pickerPlayer.ApplyFromCoordinator,
			(_, _) => { });

		detailCoordinator.SetAudioState(detailState);
		detailCoordinator.Activate();
		detailCoordinator.AttachPlayer();

		pickerCoordinator.SetAudioState(pickerState);
		pickerCoordinator.Activate();
		pickerCoordinator.AttachPlayer();

		detailCoordinator.SetVolumeFromUi(90);

		detailCoordinator.Volume.ShouldBe(90);
		detailState.Volume.Value.ShouldBe(90);
		pickerCoordinator.Volume.ShouldBe(30);
		pickerCoordinator.IsMuted.ShouldBeTrue();
		pickerState.Volume.Value.ShouldBe(30);
		pickerState.IsMuted.Value.ShouldBeTrue();
		pickerPlayer.Volume.ShouldBe(30);
		pickerPlayer.IsMuted.ShouldBeTrue();
	}

	/// <summary>
	/// <see cref="VideoPlayerAudioSyncCoordinator.Deactivate"/> 中は外部状態変更を購読せず、
	/// 再 <see cref="VideoPlayerAudioSyncCoordinator.Activate"/> 時に最新値が同期されることを確認します。
	/// </summary>
	[Fact]
	public void DeactivateAndReactivate_StopsObservingWhileInactiveAndResyncsOnActivate() {
		var state = new VideoPlayerAudioStateModel(VideoPlayerContextIds.DetailViewer, volume: 70, isMuted: false);
		var fakePlayer = new FakeFlyleafPlayer();
		var displayNotifications = new List<(int Volume, bool IsMuted)>();

		using var coordinator = new VideoPlayerAudioSyncCoordinator(
			fakePlayer.ApplyFromCoordinator,
			(v, m) => displayNotifications.Add((v, m)));

		coordinator.SetAudioState(state);
		coordinator.Activate();
		coordinator.AttachPlayer();
		fakePlayer.AppliedCalls.Clear();
		displayNotifications.Clear();

		coordinator.Deactivate();
		coordinator.DetachPlayer();

		// 非アクティブ中の外部変更は即時には適用されない
		state.Volume.Value = 25;
		state.IsMuted.Value = true;

		coordinator.Volume.ShouldBe(70);
		coordinator.IsMuted.ShouldBeFalse();
		fakePlayer.AppliedCalls.ShouldBeEmpty();
		displayNotifications.ShouldBeEmpty();

		// 再アクティブ化およびプレイヤーアタッチ時に最新値へ再同期される
		coordinator.Activate();
		coordinator.AttachPlayer();

		coordinator.Volume.ShouldBe(25);
		coordinator.IsMuted.ShouldBeTrue();
		fakePlayer.Volume.ShouldBe(25);
		fakePlayer.IsMuted.ShouldBeTrue();
		displayNotifications.ShouldBe([(25, true)]);
	}

	/// <summary>
	/// <see cref="VideoPlayerAudioSyncCoordinator.Dispose"/> 後は外部変更および操作をすべて無視することを確認します。
	/// </summary>
	[Fact]
	public void AfterDispose_IgnoresAllOperationsAndExternalChanges() {
		var state = new VideoPlayerAudioStateModel(VideoPlayerContextIds.DetailViewer, volume: 50, isMuted: false);
		var fakePlayer = new FakeFlyleafPlayer();
		var displayNotifications = new List<(int Volume, bool IsMuted)>();

		var coordinator = new VideoPlayerAudioSyncCoordinator(
			fakePlayer.ApplyFromCoordinator,
			(v, m) => displayNotifications.Add((v, m)));

		coordinator.SetAudioState(state);
		coordinator.Activate();
		coordinator.AttachPlayer();
		fakePlayer.AppliedCalls.Clear();
		displayNotifications.Clear();

		coordinator.Dispose();

		coordinator.SetVolumeFromUi(90);
		coordinator.SetMuteFromUi(true);
		coordinator.HandlePlayerAudioChanged(10, true);
		state.Volume.Value = 15;
		state.IsMuted.Value = true;

		coordinator.Volume.ShouldBe(50);
		coordinator.IsMuted.ShouldBeFalse();
		fakePlayer.AppliedCalls.ShouldBeEmpty();
		displayNotifications.ShouldBeEmpty();
	}
}