using MediaDeck.Common.Base;
using MediaDeck.Common.Extensions;
using MediaDeck.Composition.Constants;
using MediaDeck.Composition.Interfaces.MediaItemTypes.Models;
using MediaDeck.Composition.Interfaces.MediaItemTypes.ViewModels;
using MediaDeck.Composition.Stores.Config.Model;
using MediaDeck.Composition.Stores.State.Model;
using MediaDeck.Core.Models.DisplayItems;
using MediaDeck.Core.Models.Files;

namespace MediaDeck.ViewModels.Panes.DetailPanes;

/// <summary>
/// 詳細ペインのセレクター（親コンテナ）ViewModel。
/// プロパティ詳細とタグ詳細の調停を行います。
/// </summary>
[Inject(InjectServiceLifetime.Scoped)]
public class DetailSelectorViewModel : ViewModelBase {
	/// <summary>
	/// 上段（プロパティ）の最小の高さ。
	/// </summary>
	public const double PropertiesPaneMinHeight = 120;

	/// <summary>
	/// 下段（タグ）の最小の高さ。
	/// </summary>
	public const double TagsPaneMinHeight = 120;

	/// <summary>
	/// プレビュー枠の最小の高さ。
	/// </summary>
	public const double PreviewMinHeight = 180;

	/// <summary>
	/// プレビュー枠の最大の高さ。
	/// </summary>
	public const double PreviewMaxHeight = 400;

	/// <summary>
	/// プレビュー枠の幅に対する高さの比率。
	/// </summary>
	public const double PreviewHeightWidthRatio = 0.85;

	private readonly DetailSelectorModel _model;

	/// <summary>
	/// プロパティ詳細 ViewModel
	/// </summary>
	public PropertiesDetailViewModel PropertiesViewModel {
		get;
	}

	/// <summary>
	/// タグ詳細 ViewModel
	/// </summary>
	public TagsDetailViewModel TagsViewModel {
		get;
	}

	/// <summary>
	/// 選択対象ファイル群
	/// </summary>
	public BindableReactiveProperty<IMediaItemModel[]?> TargetFiles {
		get;
	} = new();

	/// <summary>
	/// 選択対象ファイルの ViewModel 群（プレビュー表示用）
	/// </summary>
	public BindableReactiveProperty<IMediaItemViewModel[]?> TargetItems {
		get;
	} = new();

	/// <summary>
	/// メインの表示（詳細ビューア・画像の比較など）ですでに大きく表示しているため、詳細ペインのプレビューを抑止するかどうか
	/// </summary>
	public BindableReactiveProperty<bool> IsPreviewSuppressed {
		get;
	} = new(false);

	/// <summary>
	/// ファイルが選択されているかどうか。
	/// </summary>
	public BindableReactiveProperty<bool> HasSelectedFiles {
		get;
	}

	/// <summary>
	/// 下段（タグ）を表示するかどうか。
	/// </summary>
	public BindableReactiveProperty<bool> ShowsTagsPane {
		get;
	}

	/// <summary>
	/// 下段（タグ）の高さ。境目をドラッグすると変わり、タブの状態に保存されます。
	/// </summary>
	public BindableReactiveProperty<double> TagsPaneHeight {
		get;
	}

	private IMediaItemModel[] TargetFileModels {
		get {
			return this.TargetFiles.Value ?? Array.Empty<IMediaItemModel>();
		}
	}

	/// <summary>
	/// <see cref="DetailSelectorViewModel"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="model">詳細セレクターモデル</param>
	/// <param name="propertiesViewModel">プロパティ詳細 ViewModel</param>
	/// <param name="tagsViewModel">タグ詳細 ViewModel</param>
	/// <param name="tabState">タブ状態モデル</param>
	/// <param name="displayItemsConfig">表示する項目の設定モデル</param>
	public DetailSelectorViewModel(
		DetailSelectorModel model,
		PropertiesDetailViewModel propertiesViewModel,
		TagsDetailViewModel tagsViewModel,
		TabStateModel tabState,
		DisplayItemsConfigModel displayItemsConfig) {
		this._model = model.AddTo(this.CompositeDisposable);
		this.PropertiesViewModel = propertiesViewModel.AddTo(this.CompositeDisposable);
		this.TagsViewModel = tagsViewModel.AddTo(this.CompositeDisposable);
		this.TargetFiles.AddTo(this.CompositeDisposable);
		this.TargetItems.AddTo(this.CompositeDisposable);
		this.IsPreviewSuppressed.AddTo(this.CompositeDisposable);
		this.TagsPaneHeight = tabState.DetailTagsPaneHeight.ToTwoWayBindableReactiveProperty(tabState.DetailTagsPaneHeight.Value, this.CompositeDisposable);

		this.ShowsTagsPane = displayItemsConfig.DetailPaneItems
			.Select(x => DisplayItemCatalog.ResolveDetailPaneItems(x).Contains(DisplayItemIds.Tags))
			.ToBindableReactiveProperty(true)
			.AddTo(this.CompositeDisposable);

		this.HasSelectedFiles = this.TargetFiles
			.Select(files => files is { Length: > 0 })
			.ToBindableReactiveProperty(this.TargetFiles.Value is { Length: > 0 })
			.AddTo(this.CompositeDisposable);

		// TargetFiles の変更を子 ViewModel へ同期
		this.TargetFiles.Subscribe(files => {
			this.PropertiesViewModel.TargetFiles.Value = files;
			this.TagsViewModel.TargetFiles.Value = files;
		}).AddTo(this.CompositeDisposable);

		// プレビュー対象・抑止状態・右ペインの開閉状態をプロパティ詳細（プレビュー）へ同期
		this.TargetItems.Subscribe(items => {
			this.PropertiesViewModel.PreviewItems.Value = items ?? [];
		}).AddTo(this.CompositeDisposable);
		this.IsPreviewSuppressed.Subscribe(suppressed => {
			this.PropertiesViewModel.IsPreviewSuppressed.Value = suppressed;
		}).AddTo(this.CompositeDisposable);
		tabState.IsRightPaneOpen.Subscribe(isOpen => {
			this.PropertiesViewModel.IsPaneVisible.Value = isOpen;
		}).AddTo(this.CompositeDisposable);

		this._model.ContentChanged
			.Subscribe(_ => this._model.Refresh(this.TargetFileModels))
			.AddTo(this.CompositeDisposable);
	}

	/// <summary>
	/// 選択対象ファイルの ViewModel 群を設定し、プレビュー用と詳細情報用の両方を更新します。
	/// </summary>
	/// <param name="items">選択対象ファイルの ViewModel 群。</param>
	public void SetTargetItems(IMediaItemViewModel[] items) {
		ArgumentNullException.ThrowIfNull(items);
		this.TargetItems.Value = items;
		this.TargetFiles.Value = items.Select(v => v.FileModel).ToArray();
	}

	/// <summary>
	/// 現在の選択対象ファイル群で詳細ペイン（プロパティ・タグ）を再計算します。
	/// </summary>
	public void Refresh() {
		this._model.Refresh(this.TargetFileModels);
	}

	/// <summary>
	/// プレビュー枠の幅から高さを算出します。ファイル切り替え時に下のプロパティ欄が上下に動かないよう、幅だけで決めます。
	/// </summary>
	/// <param name="availableWidth">プレビュー枠の幅。</param>
	/// <returns>プレビュー枠の高さ。幅がまだ決まっていない場合は <see cref="PreviewMinHeight"/>。</returns>
	public static double CalculatePreviewHeight(double availableWidth) {
		if (!double.IsFinite(availableWidth) || availableWidth <= 0) {
			return PreviewMinHeight;
		}
		return Math.Clamp(Math.Round(availableWidth * PreviewHeightWidthRatio), PreviewMinHeight, PreviewMaxHeight);
	}

	/// <summary>
	/// 上段（プロパティ）が最小の高さを保てるように、下段（タグ）の最大の高さを算出します。
	/// </summary>
	/// <param name="containerHeight">上段・境目・下段を合わせた領域の高さ。</param>
	/// <param name="splitterHeight">境目のスプリッターの高さ。</param>
	/// <returns>下段の最大の高さ。領域の高さがまだ決まっていない場合は <see cref="double.PositiveInfinity"/>。</returns>
	public static double CalculateTagsPaneMaxHeight(double containerHeight, double splitterHeight) {
		if (!double.IsFinite(containerHeight) || containerHeight <= 0) {
			return double.PositiveInfinity;
		}
		return Math.Max(TagsPaneMinHeight, containerHeight - splitterHeight - PropertiesPaneMinHeight);
	}
}