using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Objects;
using MediaDeck.MediaItemTypes.Base.ViewModels;
using MediaDeck.MediaItemTypes.Video.Models;

namespace MediaDeck.MediaItemTypes.Video.ViewModels;

/// <summary>
/// 動画用の一括サムネイル再生成設定ViewModel。秒指定・%指定・ランダムを切り替え可能。
/// </summary>
[Inject(InjectServiceLifetime.Transient)]
public class VideoBulkThumbnailConfigViewModel : BulkThumbnailConfigViewModelBase {
	/// <summary>
	/// <see cref="VideoBulkThumbnailConfigViewModel"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	public VideoBulkThumbnailConfigViewModel() : base(MediaType.Video) {
		this.Mode.AddTo(this.CompositeDisposable);
		this.Seconds.AddTo(this.CompositeDisposable);
		this.Percentage.AddTo(this.CompositeDisposable);
	}

	/// <summary>
	/// 抽出位置の指定方法。
	/// </summary>
	public BindableReactiveProperty<VideoBulkThumbnailMode> Mode {
		get;
	} = new(VideoBulkThumbnailMode.Percentage);

	/// <summary>
	/// 開始からの秒数。
	/// </summary>
	public BindableReactiveProperty<double> Seconds {
		get;
	} = new(0);

	/// <summary>
	/// 全体長における % (0-100)。
	/// </summary>
	public BindableReactiveProperty<double> Percentage {
		get;
	} = new(20);

	/// <inheritdoc />
	public override ThumbnailRegenerationSettings CreateSettings() {
		return new VideoThumbnailRegenerationSettings(this.Mode.Value, this.Seconds.Value, this.Percentage.Value);
	}

	/// <inheritdoc />
	public override void ApplySettings(ThumbnailRegenerationSettings settings) {
		if (settings is VideoThumbnailRegenerationSettings video) {
			this.Mode.Value = video.Mode;
			this.Seconds.Value = video.Seconds;
			this.Percentage.Value = video.Percentage;
		}
	}
}