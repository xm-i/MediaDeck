using MediaDeck.Common.Base;
using MediaDeck.Common.Extensions;
using MediaDeck.Composition.Enum;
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

		this.FitModeOptions = [
			new ThumbnailFitModeOption {
				FitMode = ThumbnailFitMode.Contain,
				DisplayName = stringProvider.GetString("Config_Thumbnail_FitMode_Contain"),
				Description = stringProvider.GetString("Config_Thumbnail_FitMode_ContainDescription")
			},
			new ThumbnailFitModeOption {
				FitMode = ThumbnailFitMode.Cover,
				DisplayName = stringProvider.GetString("Config_Thumbnail_FitMode_Cover"),
				Description = stringProvider.GetString("Config_Thumbnail_FitMode_CoverDescription")
			},
			new ThumbnailFitModeOption {
				FitMode = ThumbnailFitMode.Fill,
				DisplayName = stringProvider.GetString("Config_Thumbnail_FitMode_Fill"),
				Description = stringProvider.GetString("Config_Thumbnail_FitMode_FillDescription")
			},
		];
		var currentFitMode = thumbnailConfig.FitMode.Value;
		var initialFitMode = Array.Find(this.FitModeOptions, x => x.FitMode == currentFitMode)
							 ?? this.FitModeOptions[0];
		this.SelectedFitMode = new BindableReactiveProperty<ThumbnailFitModeOption>(initialFitMode)
			.AddTo(this.CompositeDisposable);
		// 画面側の選択が外れて null が届いても、設定は変えない
		this.SelectedFitMode
			.Where(option => option is not null)
			.Subscribe(option => thumbnailConfig.FitMode.Value = option.FitMode)
			.AddTo(this.CompositeDisposable);

		this.DisableEnlargement = thumbnailConfig.DisableEnlargement
			.ToTwoWayBindableReactiveProperty(thumbnailConfig.DisableEnlargement.Value, this.CompositeDisposable)
			.AddTo(this.CompositeDisposable);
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
	/// サムネイルを枠にどう合わせるかの選択肢
	/// </summary>
	public ThumbnailFitModeOption[] FitModeOptions {
		get;
	}

	/// <summary>
	/// 選択中の、サムネイルを枠にどう合わせるか
	/// </summary>
	public BindableReactiveProperty<ThumbnailFitModeOption> SelectedFitMode {
		get;
	}

	/// <summary>
	/// 枠より小さい画像と動画を拡大せず、元の大きさで表示するか
	/// </summary>
	public BindableReactiveProperty<bool> DisableEnlargement {
		get;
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

/// <summary>
/// サムネイルを枠にどう合わせるかの選択肢
/// </summary>
public sealed class ThumbnailFitModeOption {
	/// <summary>
	/// 枠への合わせ方
	/// </summary>
	public ThumbnailFitMode FitMode {
		get;
		init;
	}

	/// <summary>
	/// 画面に表示する名前
	/// </summary>
	public string DisplayName {
		get;
		init;
	} = string.Empty;

	/// <summary>
	/// 画面に表示する説明
	/// </summary>
	public string Description {
		get;
		init;
	} = string.Empty;

	/// <inheritdoc/>
	public override string ToString() {
		return this.DisplayName;
	}
}