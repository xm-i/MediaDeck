using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces.MediaItemTypes.Models;
using MediaDeck.MediaItemTypes.Base.ViewModels;

namespace MediaDeck.MediaItemTypes.Video.ViewModels;

/// <summary>
/// 動画のメディアアイテムViewModel
/// </summary>
public class VideoMediaItemViewModel() : BaseMediaItemViewModel(MediaType.Video) {
	private BindableReactiveProperty<double?>? _duration;

	/// <summary>
	/// 動画の長さ（秒）
	/// </summary>
	public BindableReactiveProperty<double?> Duration {
		get {
			return this._duration ?? throw new InvalidOperationException($"{this.GetType().Name} is not initialized.");
		}
	}

	public override void Initialize(IMediaItemModel fileModel) {
		this._duration = new BindableReactiveProperty<double?>(fileModel.Duration)
			.AddTo(this.CompositeDisposable);
		base.Initialize(fileModel);
	}

	/// <inheritdoc />
	protected override void OnModelChanged() {
		base.OnModelChanged();
		if (!this.Duration.IsCompletedOrDisposed) {
			this.Duration.Value = this.FileModel.Duration;
		}
	}
}