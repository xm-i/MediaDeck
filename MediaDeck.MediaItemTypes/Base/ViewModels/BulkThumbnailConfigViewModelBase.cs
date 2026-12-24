using MediaDeck.Common.Base;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces.MediaItemTypes.ViewModels;
using MediaDeck.Composition.Objects;

namespace MediaDeck.MediaItemTypes.Base.ViewModels;

/// <summary>
/// 一括サムネイル再生成用の設定ViewModel基底クラス。
/// 派生クラスは <see cref="CreateSettings"/> で画面の入力値を取り出す。生成と保存は <see cref="MediaDeck.Composition.Interfaces.MediaItemTypes.Models.IThumbnailRegenerator"/> が行う。
/// </summary>
/// <param name="mediaType">対象とするメディアタイプ。</param>
public abstract class BulkThumbnailConfigViewModelBase(MediaType mediaType) : ViewModelBase, IBulkThumbnailConfigViewModel {
	/// <inheritdoc />
	public MediaType MediaType {
		get;
	} = mediaType;

	/// <inheritdoc />
	public abstract ThumbnailRegenerationSettings CreateSettings();
}