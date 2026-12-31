using MediaDeck.Composition.Interfaces.MediaItemTypes.ViewModels;
using MediaDeck.Composition.Interfaces.Services;
using MediaDeck.Composition.Stores.Config.Model;
using MediaDeck.Composition.Stores.State.Model;
using MediaDeck.Core.Models.Files;

namespace MediaDeck.ViewModels.Panes.ViewerPanes;

/// <summary>
/// 単一メディアの詳細情報・プレビューを表示するビューの ViewModel。
/// </summary>
[Inject(InjectServiceLifetime.Transient)]
public class DetailViewerViewModel : ViewerPaneViewModelBase, IDetailViewerViewModel {
	/// <summary>
	/// <see cref="DetailViewerViewModel"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="filesManager">ファイルマネージャ。</param>
	/// <param name="mediaContentLibraryViewModel">メディアライブラリ ViewModel。</param>
	/// <param name="searchConditionManagerViewModel">検索条件マネージャ ViewModel。</param>
	/// <param name="tabState">タブ状態モデル。</param>
	/// <param name="executionConfig">外部実行設定モデル。</param>
	/// <param name="uiConfig">UI 設定モデル。</param>
	/// <param name="clipboardService">クリップボード操作サービス。</param>
	/// <param name="fileRecycler">ファイルをごみ箱へ移動するサービス。</param>
	/// <param name="internalViewerLauncher">内部ビューアを開くための窓口。</param>
	/// <param name="fileReanalyzer">ファイルを再解析するサービス。</param>
	/// <param name="rateShortcut">数字キーで評価を付ける操作の ViewModel。</param>
	/// <param name="preview">ファイルを大きく表示するプレビューの ViewModel。</param>
	/// <param name="internalViewer">内部ビューアの ViewModel。</param>
	public DetailViewerViewModel(
		FilesManager filesManager,
		MediaContentLibraryViewModel mediaContentLibraryViewModel,
		SearchConditionManagerViewModel searchConditionManagerViewModel,
		TabStateModel tabState,
		ExecutionConfigModel executionConfig,
		UiConfigModel uiConfig,
		IClipboardService clipboardService,
		FileRecycler fileRecycler,
		IInternalViewerLauncher internalViewerLauncher,
		FileReanalyzer fileReanalyzer,
		RateShortcutViewModel rateShortcut,
		MediaPreviewViewModel preview,
		InternalViewerViewModel internalViewer)
		: base(ViewerType.Detail, "Detail", filesManager, mediaContentLibraryViewModel, searchConditionManagerViewModel, tabState, executionConfig, uiConfig, clipboardService, fileRecycler, internalViewerLauncher, fileReanalyzer, rateShortcut) {
		this.Preview = preview.AddTo(this.CompositeDisposable);
		this.SelectedFile = new BindableReactiveProperty<IMediaItemViewModel?>(null).AddTo(this.CompositeDisposable);
		this.SelectedFilePath = new BindableReactiveProperty<string?>(null).AddTo(this.CompositeDisposable);
		this.SelectedFileThumbnailFilePath = new BindableReactiveProperty<string?>(null).AddTo(this.CompositeDisposable);

		mediaContentLibraryViewModel.SelectedFile.Subscribe(x => {
			this.SelectedFile.Value = x;
			this.SelectedFilePath.Value = x?.FilePath;
			this.SelectedFileThumbnailFilePath.Value = x?.ThumbnailFilePath.Value;
		}).AddTo(this.CompositeDisposable);

		// 内部ビューアを上に重ねている間は、動画が二重に再生されないように表示を止める
		this.Preview.SetSource(this.SelectedFile, internalViewer.IsOpen.Select(isOpen => !isOpen));

		// 何も選択せずに開いたときは、先頭のファイルを選んで表示する
		this.IsSelected
			.Subscribe(isSelected => {
				if (isSelected) {
					mediaContentLibraryViewModel.SelectFirstFileIfNoneSelected();
				} else {
					mediaContentLibraryViewModel.CancelFirstFileSelection();
				}
			})
			.AddTo(this.CompositeDisposable);
	}

	/// <summary>
	/// ファイルを大きく表示するプレビューの ViewModel を取得します。
	/// </summary>
	public MediaPreviewViewModel Preview {
		get;
	}

	/// <inheritdoc/>
	public BindableReactiveProperty<IMediaItemViewModel?> SelectedFile {
		get;
	}

	/// <inheritdoc/>
	public BindableReactiveProperty<string?> SelectedFilePath {
		get;
	}

	/// <inheritdoc/>
	public BindableReactiveProperty<string?> SelectedFileThumbnailFilePath {
		get;
	}
}