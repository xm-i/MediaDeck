using System.Threading;
using System.Threading.Tasks;

using MediaDeck.Common.Base;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces.MediaItemTypes.ViewModels;

namespace MediaDeck.MediaItemTypes.Unknown.ViewModels;

/// <summary>
/// Unknown 用のダミー設定 ViewModel。何もしない。
/// </summary>
[Inject(InjectServiceLifetime.Transient)]
public class UnknownBulkThumbnailConfigViewModel : ViewModelBase, IBulkThumbnailConfigViewModel {
	public MediaType MediaType {
		get;
	} = MediaType.Unknown;

	public Task ApplyToAsync(IMediaItemViewModel target, CancellationToken cancellationToken) {
		return Task.CompletedTask;
	}

	/// <summary>
	/// 不明な種別のサムネイルは別の画像ファイルを指定したものだけで、元の画像を持っていないため作り直しません。
	/// </summary>
	/// <param name="target">対象メディアアイテム ViewModel。</param>
	/// <param name="cancellationToken">処理中断トークン。</param>
	/// <returns>常に false。</returns>
	public Task<bool> ApplyCurrentMethodAsync(IMediaItemViewModel target, CancellationToken cancellationToken) {
		return Task.FromResult(false);
	}
}