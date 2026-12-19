using System.Threading.Tasks;
using CommunityToolkit.Mvvm.DependencyInjection;
using FlyleafLib.MediaPlayer;
using MediaDeck.Composition.Constants;
using MediaDeck.Composition.Interfaces;
using MediaDeck.Composition.Interfaces.MediaItemTypes.ViewModels;
using MediaDeck.Composition.Interfaces.Services;
using MediaDeck.Composition.Objects;
using MediaDeck.MediaItemTypes.UI.Base.Views;
using MediaDeck.MediaItemTypes.UI.Video.Services;
using MediaDeck.MediaItemTypes.Video.ViewModels;
using Microsoft.Extensions.Logging;
using Microsoft.UI.Xaml;

namespace MediaDeck.MediaItemTypes.UI.Video.Views;

/// <summary>
/// ビデオプレビュー詳細ビューのコントロール。
/// </summary>
public sealed partial class VideoDetailViewerPreviewControlView : VideoDetailViewerPreviewControlViewUserControl, ISeekablePreview, IDeferredDetailPreview {
	private bool _isSettingThumbnail;
	private bool _deferLargeThumbnailOnNextViewModelChange;

	/// <summary>
	/// プレイヤーインスタンスを取得します。未初期化の場合は null を返します。
	/// </summary>
	public Player? Player {
		get {
			return this.PlayerControl.Player;
		}
	}

	/// <summary>
	/// <see cref="VideoDetailViewerPreviewControlView"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	public VideoDetailViewerPreviewControlView() {
		this.InitializeComponent();
		this.PlayerControl.AudioState = VideoPlayerAudioStateResolver.TryResolve(VideoPlayerContextIds.DetailViewer);
		this.PlayerControl.SetThumbnailRequested += this.OnSetThumbnailRequested;
		this.Unloaded += this.OnUnloaded;
	}

	/// <inheritdoc />
	public bool SkipBy(TimeSpan delta) {
		return this.PlayerControl.SkipBy(delta);
	}

	/// <inheritdoc />
	public bool PlayFrom(TimeSpan position) {
		return this.PlayerControl.PlayFrom(position);
	}

	/// <summary>
	/// 「現在のフレームをサムネイルに設定」が選ばれたとき、その再生位置のフレームでサムネイルを作り直して保存します。
	/// </summary>
	/// <param name="sender">イベント発生元。</param>
	/// <param name="time">再生位置。</param>
	private async void OnSetThumbnailRequested(object? sender, TimeSpan time) {
		if (this.ViewModel is not { } fileViewModel || this._isSettingThumbnail) {
			return;
		}
		this._isSettingThumbnail = true;
		var notificationService = Ioc.Default.GetService<IAppNotificationService>();
		var stringProvider = Ioc.Default.GetService<IStringProvider>();
		try {
			var succeeded = await SetThumbnailAsync(fileViewModel, time);
			var key = succeeded ? "VideoPlayer_ThumbnailSet" : "VideoPlayer_ThumbnailFailed";
			var message = stringProvider?.GetString(key) ?? key;
			notificationService?.Notify(succeeded ? AppNotification.Success(message) : AppNotification.Error(message));
		} catch (Exception ex) {
			Ioc.Default.GetService<ILogger<VideoDetailViewerPreviewControlView>>()?.LogError(ex, "動画のサムネイル設定に失敗しました。Path={Path}", fileViewModel.FilePath);
			var message = stringProvider?.GetString("VideoPlayer_ThumbnailFailed") ?? "VideoPlayer_ThumbnailFailed";
			notificationService?.Notify(AppNotification.Error(message));
		} finally {
			this._isSettingThumbnail = false;
		}
	}

	/// <summary>
	/// サムネイル選択画面と同じ処理で、指定した再生位置のフレームからサムネイルを作って保存します。
	/// </summary>
	/// <param name="fileViewModel">対象の動画。</param>
	/// <param name="time">再生位置。</param>
	/// <returns>保存できた場合は <c>true</c>。</returns>
	private static async Task<bool> SetThumbnailAsync(IMediaItemViewModel fileViewModel, TimeSpan time) {
		using var picker = Ioc.Default.GetRequiredService<VideoThumbnailPickerViewModel>();
		await picker.LoadAsync(fileViewModel);
		picker.Time.Value = time;
		await picker.RecreateThumbnailAsync();
		if (picker.HasError.Value || picker.CandidateThumbnail.Value is null) {
			return false;
		}
		await picker.SaveAsync();
		return picker.IsSaved.Value;
	}

	/// <inheritdoc />
	public void ShowStagedPreview(IMediaItemViewModel item) {
		this._deferLargeThumbnailOnNextViewModelChange = true;
		try {
			if (ReferenceEquals(this.ViewModel, item)) {
				this.ApplyViewModel(item, startStage2Immediately: false);
			} else {
				this.ViewModel = item;
			}
		} finally {
			this._deferLargeThumbnailOnNextViewModelChange = false;
		}
	}

	/// <inheritdoc />
	public void PromotePreview() {
		this.PlayerControl.PromoteLargeThumbnail();
	}

	/// <summary>
	/// ViewModelが変更された際の処理。300px サムネイルの即表示と大きいサムネイルへの段階的差し替え、
	/// およびメタデータ上の再生時間を用いた遅延オープン待機を設定します。
	/// </summary>
	/// <param name="oldViewModel">古いViewModel。</param>
	/// <param name="newViewModel">新しいViewModel。</param>
	protected override void OnViewModelChanged(IMediaItemViewModel? oldViewModel, IMediaItemViewModel? newViewModel) {
		if (newViewModel is null) {
			this.PlayerControl.Stop();
			this.PlayerControl.ClearThumbnail();
			base.OnViewModelChanged(oldViewModel, newViewModel);
			return;
		}

		this.ApplyViewModel(newViewModel, startStage2Immediately: !this._deferLargeThumbnailOnNextViewModelChange);
		base.OnViewModelChanged(oldViewModel, newViewModel);
	}

	/// <summary>
	/// 対象アイテムのサムネイルおよび遅延オープン待機状態をプレイヤーへ適用します。
	/// </summary>
	/// <param name="newViewModel">表示対象のファイル ViewModel。</param>
	/// <param name="startStage2Immediately">大きいサムネイルの読み込みを即座に開始するかどうか。</param>
	private void ApplyViewModel(IMediaItemViewModel newViewModel, bool startStage2Immediately) {
		TimeSpan? knownDuration = newViewModel.FileModel.Duration is { } seconds and > 0
			? TimeSpan.FromSeconds(seconds)
			: null;
		this.PlayerControl.PrepareDeferredOpen(newViewModel.FilePath, knownDuration);
		this.PlayerControl.SetProgressiveThumbnail(
			newViewModel.ThumbnailFilePath.Value,
			newViewModel.LargeThumbnailFilePath.Value,
			newViewModel.FileModel.ThumbnailSize,
			newViewModel.FileModel.LargeThumbnailSize,
			(int?)newViewModel.FileModel.Resolution?.Width,
			(int?)newViewModel.FileModel.Resolution?.Height,
			startStage2Immediately: startStage2Immediately);
	}

	/// <summary>
	/// コントロールがアンロードされた際の処理。再生を停止します。
	/// </summary>
	/// <param name="sender">イベント発生元。</param>
	/// <param name="e">イベント引数。</param>
	private void OnUnloaded(object sender, RoutedEventArgs e) {
		this.PlayerControl.Stop();
		this.PlayerControl.ClearThumbnail();
	}
}

/// <summary>
/// <see cref="VideoDetailViewerPreviewControlView"/> のジェネリック基底クラス。
/// </summary>
public class VideoDetailViewerPreviewControlViewUserControl : UserControlBase<IMediaItemViewModel>;