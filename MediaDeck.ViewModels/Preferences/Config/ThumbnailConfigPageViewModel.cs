using MediaDeck.Common.Base;
using MediaDeck.Common.Extensions;
using MediaDeck.Composition.Interfaces;
using MediaDeck.Composition.Stores.Config.Model;

namespace MediaDeck.ViewModels.Preferences.Config;

/// <summary>
/// サムネイル設定ページのViewModel
/// </summary>
[Inject(InjectServiceLifetime.Transient)]
public class ThumbnailConfigPageViewModel : ViewModelBase, IConfigPageViewModel {
	/// <inheritdoc/>
	public string PageName {
		get;
	}

	/// <inheritdoc/>
	public string PageIconGlyph {
		get;
	} = "\uEB9F"; // Photo2 icon

	/// <inheritdoc/>
	public string PageDescription {
		get;
	}

	/// <summary>
	/// <see cref="ThumbnailConfigPageViewModel"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="thumbnailConfig">サムネイル設定モデル</param>
	/// <param name="stringProvider">文字列プロバイダー</param>
	public ThumbnailConfigPageViewModel(ThumbnailConfigModel thumbnailConfig, IStringProvider stringProvider) {
		this.PageName = stringProvider.GetString("Config_Thumbnail_Name");
		this.PageDescription = stringProvider.GetString("Config_Thumbnail_Description");

		this.ThumbnailSize = thumbnailConfig.ThumbnailSize
			.ToTwoWayBindableReactiveProperty(thumbnailConfig.ThumbnailSize.Value, this.CompositeDisposable)
			.AddTo(this.CompositeDisposable);
		this.CreateLargeThumbnail = thumbnailConfig.CreateLargeThumbnail
			.ToTwoWayBindableReactiveProperty(thumbnailConfig.CreateLargeThumbnail.Value, this.CompositeDisposable)
			.AddTo(this.CompositeDisposable);
		this.LargeThumbnailSize = thumbnailConfig.LargeThumbnailSize
			.ToTwoWayBindableReactiveProperty(thumbnailConfig.LargeThumbnailSize.Value, this.CompositeDisposable)
			.AddTo(this.CompositeDisposable);
	}

	/// <summary>
	/// 小さいサムネイル作成サイズ
	/// </summary>
	public BindableReactiveProperty<int> ThumbnailSize {
		get;
	}

	/// <summary>
	/// 画像以外のメディアに対して大きいサムネイルを作成するか
	/// </summary>
	public BindableReactiveProperty<bool> CreateLargeThumbnail {
		get;
	}

	/// <summary>
	/// 大きいサムネイル作成サイズ（長辺上限・PDF生成サイズ）
	/// </summary>
	public BindableReactiveProperty<int> LargeThumbnailSize {
		get;
	}
}