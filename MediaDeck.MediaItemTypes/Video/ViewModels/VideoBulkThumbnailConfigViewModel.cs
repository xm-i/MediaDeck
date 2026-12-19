using System.Threading.Tasks;
using FFMpegCore;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces.MediaItemTypes.ViewModels;
using MediaDeck.Composition.Stores.Config.Model;
using MediaDeck.MediaItemTypes.Base.Models;
using MediaDeck.MediaItemTypes.Base.ViewModels;
using MediaDeck.MediaItemTypes.Video.Models;

namespace MediaDeck.MediaItemTypes.Video.ViewModels;

/// <summary>
/// 動画一括サムネイル抽出位置の指定方法。
/// </summary>
public enum VideoBulkThumbnailMode {
	/// <summary>
	/// 開始から N 秒地点。
	/// </summary>
	Seconds,
	/// <summary>
	/// 全体長の N% 地点。
	/// </summary>
	Percentage
}

/// <summary>
/// 動画用の一括サムネイル再生成設定ViewModel。秒指定/%指定を切り替え可能。
/// </summary>
[Inject(InjectServiceLifetime.Transient)]
public class VideoBulkThumbnailConfigViewModel : BulkThumbnailConfigViewModelBase {
	private readonly VideoMediaItemOperator _videoOperator;

	public VideoBulkThumbnailConfigViewModel(VideoMediaItemOperator videoOperator, BaseThumbnailPickerModel thumbnailPickerModel, ConfigModel config)
		: base(MediaType.Video, thumbnailPickerModel, config) {
		this._videoOperator = videoOperator;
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

	protected override async Task<ThumbnailGenerationResult?> GenerateThumbnailsAsync(IMediaItemViewModel target) {
		var time = await this.ResolveTimeAsync(target.FilePath).ConfigureAwait(false);
		int? largeMaxSize = this._config.ThumbnailConfig.CreateLargeThumbnail.Value
			? this._config.ThumbnailConfig.LargeThumbnailSize.Value
			: null;
		var result = await this._videoOperator.CreateThumbnailsAsync(target.FileModel, this._config.ThumbnailConfig.ThumbnailSize.Value, largeMaxSize, time).ConfigureAwait(false);
		return result with {
			ThumbnailTime = time.TotalSeconds
		};
	}

	private async Task<TimeSpan> ResolveTimeAsync(string filePath) {
		if (this.Mode.Value == VideoBulkThumbnailMode.Seconds) {
			var seconds = double.IsFinite(this.Seconds.Value) ? Math.Max(0, this.Seconds.Value) : 0;
			return TimeSpan.FromSeconds(seconds);
		}
		var metadata = await FFProbe.AnalyseAsync(filePath).ConfigureAwait(false);
		var pctValue = double.IsFinite(this.Percentage.Value) ? Math.Clamp(this.Percentage.Value, 0, 100) : 0;
		var pct = pctValue / 100.0;
		return TimeSpan.FromSeconds(metadata.Duration.TotalSeconds * pct);
	}
}