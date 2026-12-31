using System.Collections.Specialized;
using MediaDeck.Common.Base;
using MediaDeck.Composition.Interfaces.MediaItemTypes.Models;
using MediaDeck.Composition.Interfaces.Services;

namespace MediaDeck.ViewModels.Panes.ViewerPanes;

/// <summary>
/// 内部ビューアの ViewModel。ファイルを開くと、一覧などの上に重ねて、そのファイルを大きく表示します。
/// 表示するのは選択中のファイルなので、詳細ペインの内容と、閉じたあとの一覧の選択も同じファイルになります。
/// </summary>
[Inject(InjectServiceLifetime.Scoped)]
public class InternalViewerViewModel : ViewModelBase {
	private readonly MediaContentLibraryViewModel _library;
	private readonly LibraryFileSelector _fileSelector;

	/// <summary>
	/// <see cref="InternalViewerViewModel"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="library">メディアライブラリ ViewModel。</param>
	/// <param name="preview">ファイルを大きく表示するプレビューの ViewModel。</param>
	/// <param name="fileSelector">一覧にないファイルを選択するクラス。</param>
	/// <param name="launcher">ファイルを開く処理から内部ビューアを開くための窓口。</param>
	public InternalViewerViewModel(MediaContentLibraryViewModel library, MediaPreviewViewModel preview, LibraryFileSelector fileSelector, IInternalViewerLauncher launcher) {
		this._library = library;
		this._fileSelector = fileSelector.AddTo(this.CompositeDisposable);
		this.Preview = preview.AddTo(this.CompositeDisposable);
		this.IsOpen = new BindableReactiveProperty<bool>(false).AddTo(this.CompositeDisposable);
		// 一覧にないファイルを選択すると、選択中のファイルの一覧にだけ入る
		var displayedFile = library.SelectedFile
			.CombineLatest(library.SelectedFiles, (file, files) => file ?? (files is [var only] ? only : null));
		this.Preview.SetSource(displayedFile, this.IsOpen);
		this.FileName = this.Preview.SelectedFile
			.Select(x => Path.GetFileName(x?.FilePath) ?? string.Empty)
			.ToBindableReactiveProperty(string.Empty)
			.AddTo(this.CompositeDisposable);
		launcher.Register(this.Open).AddTo(this.CompositeDisposable);

		// 検索し直すと、表示中のファイルのモデルと ViewModel も破棄される
		var libraryFiles = library.Files;
		Observable.FromEvent<NotifyCollectionChangedEventHandler, NotifyCollectionChangedEventArgs>(
				h => (_, e) => h(e),
				h => libraryFiles.CollectionChanged += h,
				h => libraryFiles.CollectionChanged -= h)
			.Where(e => e.Action == NotifyCollectionChangedAction.Reset)
			.Subscribe(_ => this.CloseViewer())
			.AddTo(this.CompositeDisposable);
	}

	/// <summary>
	/// ファイルを大きく表示するプレビューの ViewModel を取得します。
	/// </summary>
	public MediaPreviewViewModel Preview {
		get;
	}

	/// <summary>
	/// 内部ビューアを開いているかどうかを取得します。
	/// </summary>
	public BindableReactiveProperty<bool> IsOpen {
		get;
	}

	/// <summary>
	/// 表示しているファイルの名前を取得します。
	/// </summary>
	public BindableReactiveProperty<string> FileName {
		get;
	}

	/// <summary>
	/// ファイルを内部ビューアで開きます。一覧にないファイルは、読み込んでから表示します。
	/// </summary>
	/// <param name="file">開くファイル。</param>
	public void Open(IMediaItemModel file) {
		if (this._library.Files.FirstOrDefault(x => x.FileModel.Id == file.Id) is { } loadedFile) {
			this._library.SelectSingleFile(loadedFile);
		} else if (this._library.SelectedFiles.Value is not [var selected] || selected.FileModel.Id != file.Id) {
			this._fileSelector.Select(file.Id);
		}
		this.IsOpen.Value = true;
	}

	/// <summary>
	/// 内部ビューアを閉じ、元の表示に戻します。
	/// </summary>
	public void CloseViewer() {
		this.IsOpen.Value = false;
	}
}