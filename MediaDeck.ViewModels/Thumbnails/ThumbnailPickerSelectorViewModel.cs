using MediaDeck.Common.Base;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces.MediaItemTypes;
using MediaDeck.Composition.Interfaces.MediaItemTypes.ViewModels;
using MediaDeck.Composition.Objects;

namespace MediaDeck.ViewModels.Thumbnails;

/// <summary>
/// 選択対象メディアに応じたサムネイルピッカー ViewModel を調停するセレクター ViewModel。
/// </summary>
[Inject(InjectServiceLifetime.Transient)]
public class ThumbnailPickerSelectorViewModel : ViewModelBase {
	/// <summary>
	/// <see cref="ThumbnailPickerSelectorViewModel"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="MediaItemTypeService">メディアアイテム種別サービス</param>
	public ThumbnailPickerSelectorViewModel(IMediaItemTypeService MediaItemTypeService) {
		this.ThumbnailPickerViewModel = new BindableReactiveProperty<IThumbnailPickerViewModel?>().AddTo(this.CompositeDisposable);
		this.FileViewModel = new BindableReactiveProperty<IMediaItemViewModel>().AddTo(this.CompositeDisposable);
		this.HasTargetFile = new BindableReactiveProperty<bool>(false).AddTo(this.CompositeDisposable);
		this.IsLoading = new BindableReactiveProperty<bool>(false).AddTo(this.CompositeDisposable);
		this.TargetFileName = new BindableReactiveProperty<string>(string.Empty).AddTo(this.CompositeDisposable);
		this.TargetFilePath = new BindableReactiveProperty<string>(string.Empty).AddTo(this.CompositeDisposable);
		this.TargetMediaIconGlyph = new BindableReactiveProperty<string>("\uE8A5").AddTo(this.CompositeDisposable);
		this.HasThumbnailError = this.ThumbnailPickerViewModel
			.Select(vm => vm is null ? Observable.Return(false) : vm.HasError.AsObservable())
			.Switch()
			.ToBindableReactiveProperty(false)
			.AddTo(this.CompositeDisposable);

		this.FileViewModel.SubscribeAwait(async (x, ct) => {
			var previousVm = this.ThumbnailPickerViewModel.Value;
			this.ThumbnailPickerViewModel.Value = null;
			(previousVm as IDisposable)?.Dispose();

			if (x == null) {
				this.HasTargetFile.Value = false;
				this.TargetFileName.Value = string.Empty;
				this.TargetFilePath.Value = string.Empty;
				this.TargetMediaIconGlyph.Value = "\uE8A5";
				this.IsLoading.Value = false;
				return;
			}

			this.HasTargetFile.Value = true;
			this.TargetFilePath.Value = x.FilePath;
			var trimmedPath = x.FilePath.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
			var fileName = Path.GetFileName(trimmedPath);
			this.TargetFileName.Value = string.IsNullOrEmpty(fileName) ? x.FilePath : fileName;
			this.TargetMediaIconGlyph.Value = x.MediaType switch {
				MediaType.Image => "\uE91B",
				MediaType.Video => "\uE714",
				MediaType.Pdf => "\uEA90",
				MediaType.Archive => "\uF012",
				MediaType.FolderGroup => "\uE8B7",
				_ => "\uE8A5"
			};

			this.IsLoading.Value = true;
			IThumbnailPickerViewModel? createdVm = null;
			try {
				createdVm = MediaItemTypeService.CreateThumbnailPickerViewModel(x);
				await createdVm.LoadAsync(x);
				if (ct.IsCancellationRequested) {
					(createdVm as IDisposable)?.Dispose();
					return;
				}
				createdVm.DisplayArea = this.DisplayArea;
				this.ThumbnailPickerViewModel.Value = createdVm;
				createdVm = null;
			} finally {
				(createdVm as IDisposable)?.Dispose();
				this.IsLoading.Value = false;
			}
		}, AwaitOperation.Switch).AddTo(this.CompositeDisposable);
	}

	/// <summary>
	/// サムネイルピッカーのViewModel
	/// </summary>
	public BindableReactiveProperty<IThumbnailPickerViewModel?> ThumbnailPickerViewModel {
		get;
	}

	/// <summary>
	/// 対象ファイルのViewModel
	/// </summary>
	public BindableReactiveProperty<IMediaItemViewModel> FileViewModel {
		get;
	}

	/// <summary>
	/// 対象ファイルを選んだ一覧で、サムネイルを表示している枠の大きさを取得または設定します。不明な場合は null です。
	/// </summary>
	public ThumbnailDisplayArea? DisplayArea {
		get;
		set {
			field = value;
			this.ThumbnailPickerViewModel.Value?.DisplayArea = value;
		}
	}

	/// <summary>
	/// 対象ファイルが設定されているかどうかを取得します。
	/// </summary>
	public BindableReactiveProperty<bool> HasTargetFile {
		get;
	}

	/// <summary>
	/// 表示中のサムネイルピッカーで、直前のサムネイルの作成または保存に失敗したかどうかを取得します。
	/// </summary>
	public BindableReactiveProperty<bool> HasThumbnailError {
		get;
	}

	/// <summary>
	/// サムネイルピッカーの初期化読み込み中かどうかを取得します。
	/// </summary>
	public BindableReactiveProperty<bool> IsLoading {
		get;
	}

	/// <summary>
	/// 対象ファイル（またはフォルダ）の表示名を取得します。
	/// </summary>
	public BindableReactiveProperty<string> TargetFileName {
		get;
	}

	/// <summary>
	/// 対象ファイルのフルパスを取得します。
	/// </summary>
	public BindableReactiveProperty<string> TargetFilePath {
		get;
	}

	/// <summary>
	/// 対象メディア種別に対応するアイコングリフを取得します。
	/// </summary>
	public BindableReactiveProperty<string> TargetMediaIconGlyph {
		get;
	}

	/// <inheritdoc/>
	protected override void Dispose(bool disposing) {
		if (disposing) {
			(this.ThumbnailPickerViewModel.Value as IDisposable)?.Dispose();
		}
		base.Dispose(disposing);
	}
}