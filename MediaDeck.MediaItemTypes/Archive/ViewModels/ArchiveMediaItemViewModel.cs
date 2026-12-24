using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces;
using MediaDeck.Composition.Interfaces.MediaItemTypes.Models;
using MediaDeck.MediaItemTypes.Archive.Models;
using MediaDeck.MediaItemTypes.Base.ViewModels;

namespace MediaDeck.MediaItemTypes.Archive.ViewModels;

/// <summary>
/// アーカイブのメディアアイテムViewModel
/// </summary>
public class ArchiveMediaItemViewModel(IStringProvider stringProvider) : BaseMediaItemViewModel(MediaType.Archive) {
	private readonly IStringProvider _stringProvider = stringProvider;

	public int? FileCount {
		get;
		private set;
	}

	private BindableReactiveProperty<string>? _fileCountText;

	/// <summary>
	/// アーカイブ内のファイル数表示テキスト
	/// </summary>
	public BindableReactiveProperty<string> FileCountText {
		get {
			return this._fileCountText ?? throw new InvalidOperationException($"{this.GetType().Name} is not initialized.");
		}
	}

	public override void Initialize(IMediaItemModel fileModel) {
		if (fileModel is ArchiveMediaItemModel archiveModel) {
			this.FileCount = archiveModel.FileCount;
		}
		this._fileCountText = new BindableReactiveProperty<string>(this.FormatFileCountText())
			.AddTo(this.CompositeDisposable);
		base.Initialize(fileModel);
	}

	/// <inheritdoc />
	protected override void OnModelChanged() {
		base.OnModelChanged();
		if (this.FileModel is ArchiveMediaItemModel archiveModel) {
			this.FileCount = archiveModel.FileCount;
			if (!this.FileCountText.IsCompletedOrDisposed) {
				this.FileCountText.Value = this.FormatFileCountText();
			}
		}
	}

	private string FormatFileCountText() {
		return this.FileCount is { } c ? this._stringProvider.GetPluralString("Archive_FilesCountFormat", c) : string.Empty;
	}
}