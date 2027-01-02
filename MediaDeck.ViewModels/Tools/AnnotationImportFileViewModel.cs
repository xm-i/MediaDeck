using MediaDeck.Common.Base;
using MediaDeck.Common.Utilities;
using MediaDeck.Composition.Constants;
using MediaDeck.Composition.Interfaces.Services;
using MediaDeck.Core.Services.AnnotationImport;

namespace MediaDeck.ViewModels.Tools;

/// <summary>
/// 評価とタグを取り込むファイル 1 つ分の ViewModel。
/// </summary>
public sealed class AnnotationImportFileViewModel : ViewModelBase {
	private readonly IFilePathService _filePathService;
	private readonly string _notImportedText;
	private readonly HashSet<AnnotationTag> _selectedTags = [];

	/// <summary>
	/// <see cref="AnnotationImportFileViewModel"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="file">取り込めるものがあるファイル</param>
	/// <param name="filePathService">サムネイルの場所を求めるサービス</param>
	/// <param name="notImportedText">何も取り込まないことを表す表示</param>
	public AnnotationImportFileViewModel(AnnotationImportFile file, IFilePathService filePathService, string notImportedText) {
		ArgumentNullException.ThrowIfNull(file);
		this.File = file;
		this._filePathService = filePathService;
		this._notImportedText = notImportedText;
		this.FileName = Path.GetFileName(file.File.FilePath);
		this.AvailableTags = [.. file.Keywords.SelectMany(x => x.Tags).Distinct().OrderBy(x => x.Name, StringComparer.CurrentCulture)];
		this.ContentText = new BindableReactiveProperty<string>(string.Empty).AddTo(this.CompositeDisposable);
		this.SelectDefault();
	}

	/// <summary>
	/// 取り込めるものがあるファイルを取得します。
	/// </summary>
	public AnnotationImportFile File {
		get;
	}

	/// <summary>
	/// ファイル名を取得します。
	/// </summary>
	public string FileName {
		get;
	}

	/// <summary>
	/// ファイルのパスを取得します。
	/// </summary>
	public string FilePath {
		get {
			return this.File.File.FilePath;
		}
	}

	/// <summary>
	/// サムネイルの URI を取得します。サムネイルがない場合は代替画像です。
	/// </summary>
	public string ThumbnailUri {
		get {
			var path = this.File.File.ThumbnailFileName is { } name
				? this._filePathService.GetThumbnailAbsoluteFilePath(name, this.File.File.ThumbnailSize)
				: FilePathConstants.NoThumbnailFilePath;
			return FileUriUtility.ToFileUri(path);
		}
	}

	/// <summary>
	/// このファイルに付けられるタグを取得します（名前順）。
	/// </summary>
	public IReadOnlyList<AnnotationTag> AvailableTags {
		get;
	}

	/// <summary>
	/// 当てはまるタグが複数あるキーワードを含むかどうかを取得します。
	/// </summary>
	public bool HasMultipleCandidates {
		get {
			return this.File.Keywords.Any(x => x.Tags.Count > 1);
		}
	}

	/// <summary>
	/// 付けることにした評価とタグの表示を取得します。
	/// </summary>
	public BindableReactiveProperty<string> ContentText {
		get;
	}

	/// <summary>
	/// 評価を付けるかどうかを取得します。
	/// </summary>
	public bool IsRateSelected {
		get;
		private set;
	}

	/// <summary>
	/// 付けることにしたタグを取得します。
	/// </summary>
	public IReadOnlyCollection<AnnotationTag> SelectedTags {
		get {
			return this._selectedTags;
		}
	}

	/// <summary>
	/// 指定したタグを付けるかどうかを取得します。
	/// </summary>
	/// <param name="tag">タグ</param>
	/// <returns>付ける場合は <c>true</c></returns>
	public bool IsTagSelected(AnnotationTag tag) {
		return this._selectedTags.Contains(tag);
	}

	/// <summary>
	/// 評価を付けるかどうかを決めます。
	/// </summary>
	/// <param name="isSelected">付ける場合は <c>true</c></param>
	public void SelectRate(bool isSelected) {
		this.IsRateSelected = isSelected && this.File.Rate is not null;
		this.UpdateContentText();
	}

	/// <summary>
	/// タグを付けるかどうかを決めます。
	/// </summary>
	/// <param name="tag">タグ</param>
	/// <param name="isSelected">付ける場合は <c>true</c></param>
	public void SelectTag(AnnotationTag tag, bool isSelected) {
		if (isSelected) {
			this._selectedTags.Add(tag);
		} else {
			this._selectedTags.Remove(tag);
		}
		this.UpdateContentText();
	}

	/// <summary>
	/// 最初の選択に戻します。評価と、キーワードごとに先頭のタグを付けます。
	/// </summary>
	public void SelectDefault() {
		this.IsRateSelected = this.File.Rate is not null;
		this._selectedTags.Clear();
		this._selectedTags.UnionWith(this.File.Keywords.Select(x => x.Tags[0]));
		this.UpdateContentText();
	}

	/// <summary>
	/// 何も付けないようにします。
	/// </summary>
	public void SelectNothing() {
		this.IsRateSelected = false;
		this._selectedTags.Clear();
		this.UpdateContentText();
	}

	/// <summary>
	/// このファイルに取り込むことにした内容を取得します。
	/// </summary>
	/// <returns>取り込むことにした内容。何も付けない場合は <c>null</c></returns>
	public AnnotationImportSelection? GetSelection() {
		return this.IsRateSelected || this._selectedTags.Count > 0
			? new(this.File.File.MediaItemId, this.IsRateSelected ? this.File.Rate : null, [.. this._selectedTags])
			: null;
	}

	/// <summary>
	/// 読み上げで使う、一覧の項目の名前を返します。
	/// </summary>
	/// <returns>ファイル名と、付けることにした評価とタグ</returns>
	public override string ToString() {
		return $"{this.FileName}, {this.ContentText.Value}";
	}

	/// <summary>
	/// 付けることにした評価とタグの表示を更新します。
	/// </summary>
	private void UpdateContentText() {
		var texts = new List<string>();
		if (this.IsRateSelected && this.File.Rate is { } rate) {
			texts.Add(RateDisplayUtility.ToStarsText(rate));
		}
		if (this._selectedTags.Count > 0) {
			texts.Add(string.Join(", ", this.AvailableTags.Where(this._selectedTags.Contains).Select(x => x.Name)));
		}
		this.ContentText.Value = texts.Count == 0 ? this._notImportedText : string.Join("  ", texts);
	}
}