using System.Globalization;
using MediaDeck.Common.Base;
using MediaDeck.Common.Utilities;
using MediaDeck.Composition.Interfaces;
using MediaDeck.Composition.Interfaces.Services;
using MediaDeck.Composition.Interfaces.Tags;
using MediaDeck.Core.Services.AnnotationImport;

namespace MediaDeck.ViewModels.Tools;

/// <summary>
/// ファイルごとに、付ける評価とタグを選ぶ画面の ViewModel。
/// </summary>
[Inject(InjectServiceLifetime.Transient)]
public class AnnotationImportSelectionViewModel : ViewModelBase {
	private readonly ITagsManager _tagsManager;
	private readonly IFilePathService _filePathService;
	private readonly IStringProvider _stringProvider;
	private readonly SerialDisposable _filesLifetime = new();
	private readonly SerialDisposable _optionsLifetime = new();

	/// <summary>まとめて選び直している途中かどうか。途中では、行の変化をファイルに反映しない</summary>
	private bool _isRefreshing;

	/// <summary>
	/// <see cref="AnnotationImportSelectionViewModel"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="tagsManager">タグマネージャー</param>
	/// <param name="filePathService">サムネイルの場所を求めるサービス</param>
	/// <param name="stringProvider">文字列リソース</param>
	public AnnotationImportSelectionViewModel(ITagsManager tagsManager, IFilePathService filePathService, IStringProvider stringProvider) {
		this._tagsManager = tagsManager;
		this._filePathService = filePathService;
		this._stringProvider = stringProvider;
		this._filesLifetime.AddTo(this.CompositeDisposable);
		this._optionsLifetime.AddTo(this.CompositeDisposable);
		this.Files = new BindableReactiveProperty<IReadOnlyList<AnnotationImportFileViewModel>>([]).AddTo(this.CompositeDisposable);
		this.FirstFile = new BindableReactiveProperty<AnnotationImportFileViewModel?>().AddTo(this.CompositeDisposable);
		this.SelectedFiles = new BindableReactiveProperty<IReadOnlyList<AnnotationImportFileViewModel>>([]).AddTo(this.CompositeDisposable);
		this.Options = new BindableReactiveProperty<IReadOnlyList<IAnnotationImportOptionItem>>([]).AddTo(this.CompositeDisposable);
		this.Summary = new BindableReactiveProperty<AnnotationImportSummary>().AddTo(this.CompositeDisposable);
		this.SelectedFiles.Subscribe(this.ShowOptions).AddTo(this.CompositeDisposable);

		this.HasSelectedFiles = this.SelectedFiles.Select(x => x.Count > 0).ToBindableReactiveProperty(false).AddTo(this.CompositeDisposable);
		this.SelectedFilesTitle = this.SelectedFiles.Select(this.GetTitle).ToBindableReactiveProperty(string.Empty).AddTo(this.CompositeDisposable);
		this.SelectedFilesDetail = this.SelectedFiles
			.Select(x => x is [var file] ? Path.GetDirectoryName(file.FilePath) ?? string.Empty : string.Empty)
			.ToBindableReactiveProperty(string.Empty)
			.AddTo(this.CompositeDisposable);
		this.SelectDefaultCommand = this.HasSelectedFiles.ToReactiveCommand().AddTo(this.CompositeDisposable);
		this.SelectDefaultCommand.Subscribe(_ => this.UpdateSelectedFiles(x => x.SelectDefault())).AddTo(this.CompositeDisposable);
		this.SelectNothingCommand = this.HasSelectedFiles.ToReactiveCommand().AddTo(this.CompositeDisposable);
		this.SelectNothingCommand.Subscribe(_ => this.UpdateSelectedFiles(x => x.SelectNothing())).AddTo(this.CompositeDisposable);
	}

	/// <summary>
	/// 取り込めるものがあるファイルを取得します。
	/// </summary>
	public BindableReactiveProperty<IReadOnlyList<AnnotationImportFileViewModel>> Files {
		get;
	}

	/// <summary>
	/// 一覧を表示したときに、最初に選んでおくファイルを取得します。ファイルがない場合は <c>null</c> です。
	/// </summary>
	public BindableReactiveProperty<AnnotationImportFileViewModel?> FirstFile {
		get;
	}

	/// <summary>
	/// 一覧で選んでいるファイルを取得します。一覧の選択が変わるたびに、画面から設定されます。
	/// </summary>
	public BindableReactiveProperty<IReadOnlyList<AnnotationImportFileViewModel>> SelectedFiles {
		get;
	}

	/// <summary>
	/// 選んでいるファイルに付けられる評価とタグを、見出しを付けて並べたものを取得します。
	/// </summary>
	public BindableReactiveProperty<IReadOnlyList<IAnnotationImportOptionItem>> Options {
		get;
	}

	/// <summary>
	/// 今の選択で取り込んだときの件数を取得します。
	/// </summary>
	public BindableReactiveProperty<AnnotationImportSummary> Summary {
		get;
	}

	/// <summary>
	/// 一覧でファイルを選んでいるかどうかを取得します。
	/// </summary>
	public BindableReactiveProperty<bool> HasSelectedFiles {
		get;
	}

	/// <summary>
	/// 選んでいるファイルの表示を取得します。1 つだけの場合はファイル名、複数の場合は件数です。
	/// </summary>
	public BindableReactiveProperty<string> SelectedFilesTitle {
		get;
	}

	/// <summary>
	/// 選んでいるファイルのフォルダのパスを取得します。1 つだけを選んでいる場合以外は空です。
	/// </summary>
	public BindableReactiveProperty<string> SelectedFilesDetail {
		get;
	}

	/// <summary>
	/// 選んでいるファイルを、最初の選択に戻すコマンドを取得します。
	/// </summary>
	public ReactiveCommand SelectDefaultCommand {
		get;
	}

	/// <summary>
	/// 選んでいるファイルに、何も付けないようにするコマンドを取得します。
	/// </summary>
	public ReactiveCommand SelectNothingCommand {
		get;
	}

	/// <summary>
	/// ファイルの一覧を入れ替えます。評価と、キーワードごとに先頭のタグを選んでおきます。
	/// </summary>
	/// <param name="files">取り込めるものがあるファイル。一覧を消す場合は空</param>
	public void Show(IReadOnlyList<AnnotationImportFile> files) {
		ArgumentNullException.ThrowIfNull(files);
		var notImportedText = this._stringProvider.GetString("AnnotationImport_NotImported");
		var lifetime = new CompositeDisposable(files.Count);
		var items = files.Select(x => new AnnotationImportFileViewModel(x, this._filePathService, notImportedText).AddTo(lifetime)).ToArray();
		this.FirstFile.Value = null;
		this.Files.Value = items;
		this.FirstFile.Value = items.FirstOrDefault();
		this.SelectedFiles.Value = items.Take(1).ToArray();
		this.UpdateSummary();
		// 前の一覧は、表示から外したあとに破棄する
		this._filesLifetime.Disposable = lifetime;
	}

	/// <summary>
	/// ファイルごとに取り込むことにした内容を取得します。
	/// </summary>
	/// <returns>取り込むことにした内容。何も付けないファイルは含まない</returns>
	public IReadOnlyCollection<AnnotationImportSelection> GetSelections() {
		return [.. this.Files.Value.Select(x => x.GetSelection()).OfType<AnnotationImportSelection>()];
	}

	/// <summary>
	/// 選んでいるファイルの表示を作ります。
	/// </summary>
	/// <param name="files">選んでいるファイル</param>
	/// <returns>1 つだけの場合はファイル名、複数の場合は件数、ない場合は空</returns>
	private string GetTitle(IReadOnlyList<AnnotationImportFileViewModel> files) {
		return files switch {
			[] => string.Empty,
			[var file] => file.FileName,
			_ => this._stringProvider.GetPluralString("AnnotationImport_SelectedFiles", files.Count, files.Count.ToString("N0", CultureInfo.CurrentCulture))
		};
	}

	/// <summary>
	/// 選んでいるファイルに付けられる評価とタグを表示します。
	/// </summary>
	/// <param name="files">選んでいるファイル</param>
	private void ShowOptions(IReadOnlyList<AnnotationImportFileViewModel> files) {
		var lifetime = new CompositeDisposable();
		var items = this.CreateOptions(files);
		foreach (var option in items.OfType<AnnotationImportOptionViewModel>()) {
			option.AddTo(lifetime);
			option.IsSelected.Skip(1).Subscribe(x => this.ApplyOption(option, x)).AddTo(lifetime);
		}
		this.Options.Value = items;
		// 前の一覧は、表示から外したあとに破棄する
		this._optionsLifetime.Disposable = lifetime;
	}

	/// <summary>
	/// 付けられる評価とタグを、見出しを付けて並べます。
	/// </summary>
	/// <param name="files">選んでいるファイル</param>
	/// <returns>見出しと行</returns>
	private IReadOnlyList<IAnnotationImportOptionItem> CreateOptions(IReadOnlyList<AnnotationImportFileViewModel> files) {
		var items = new List<IAnnotationImportOptionItem>();
		var showsFileCount = files.Count > 1;
		var ratedFiles = files.Where(x => x.File.Rate is not null).ToArray();
		if (ratedFiles.Length > 0) {
			var title = string.Join(", ", ratedFiles.Select(x => x.File.Rate!.Value).Distinct().OrderDescending().Select(RateDisplayUtility.ToStarsText));
			items.Add(this.CreateHeader("RateSection"));
			items.Add(new AnnotationImportOptionViewModel(null, ratedFiles, title, string.Empty, showsFileCount));
		}

		var filesByTag = files.SelectMany(x => x.AvailableTags.Select(tag => (Tag: tag, File: x))).ToLookup(x => x.Tag, x => x.File);
		var keywords = files.SelectMany(x => x.File.Keywords).Distinct().OrderBy(x => x.Name, StringComparer.CurrentCulture).ToArray();
		var keywordsByTag = keywords.SelectMany(x => x.Tags.Select(tag => (Tag: tag, x.Name))).ToLookup(x => x.Tag, x => x.Name);
		var shownTags = new HashSet<AnnotationTag>();

		// 選んでもらう必要があるものを先に出す。同じタグを 2 か所に出すと、片方だけ外しても付くように見えるため、1 か所だけに出す
		foreach (var keyword in keywords.Where(x => x.Tags.Count > 1)) {
			var tags = keyword.Tags.Where(shownTags.Add).ToArray();
			if (tags.Length > 0) {
				items.Add(this.CreateHeader("MultipleSection", keyword.Name));
				items.AddRange(tags.Select(x => CreateRow(x, [])));
			}
		}
		var singleTags = keywords.SelectMany(x => x.Tags).Where(shownTags.Add).OrderBy(x => x.Name, StringComparer.CurrentCulture).ToArray();
		if (singleTags.Length > 0) {
			items.Add(singleTags.Any(x => x.ExistingTag is null)
				? this.CreateHeader("TagSection")
				: new AnnotationImportOptionHeader(this._stringProvider.GetString("AnnotationImport_TagSection"), string.Empty));
			items.AddRange(singleTags.Select(x => CreateRow(x, keywordsByTag[x])));
		}
		return items;

		// タグの行を作る。タグ名と違うキーワードから付ける場合は、キーワードも出す
		AnnotationImportOptionViewModel CreateRow(AnnotationTag tag, IEnumerable<string> keywordNames) {
			var aliases = string.Join(", ", keywordNames.Where(x => !SqliteNoCaseComparer.Instance.Equals(x, tag.Name)));
			string[] details = [this.GetPath(tag), aliases.Length == 0 ? string.Empty : this._stringProvider.GetString("AnnotationImport_KeywordDetail", aliases)];
			return new(tag, [.. filesByTag[tag]], tag.Name, string.Join(" · ", details.Where(x => x.Length > 0)), showsFileCount);
		}
	}

	/// <summary>
	/// 説明の付いた見出しを作ります。
	/// </summary>
	/// <param name="key">文言のキー</param>
	/// <param name="args">見出しに入れる値</param>
	/// <returns>見出し</returns>
	private AnnotationImportOptionHeader CreateHeader(string key, params object[] args) {
		return new(this._stringProvider.GetString($"AnnotationImport_{key}", args), this._stringProvider.GetString($"AnnotationImport_{key}Description"));
	}

	/// <summary>
	/// タグを見分けるための、上の階層の表示を作ります。親がない今あるタグは、カテゴリの名前にします。
	/// </summary>
	/// <param name="tag">タグ</param>
	/// <returns>最上位から並べたタグ名か、カテゴリの名前。どちらもない場合は空</returns>
	private string GetPath(AnnotationTag tag) {
		if (tag.ExistingTag is { } existing) {
			var ancestors = this._tagsManager.GetAncestorTags(existing);
			return ancestors.Count == 0 && existing.TagCategoryId is not null
				? existing.TagCategory.TagCategoryName
				: JoinPath(ancestors.Select(x => x.TagName));
		}
		var names = new List<string>();
		for (var parent = tag.Parent; parent is not null; parent = parent.Parent) {
			names.Add(parent.Name);
			if (parent.ExistingTag is { } existingParent) {
				names.AddRange(this._tagsManager.GetAncestorTags(existingParent).Select(x => x.TagName));
			}
		}
		return JoinPath(names);
	}

	/// <summary>
	/// 下の階層から並べたタグ名を、最上位からのパスの表示にします。
	/// </summary>
	private static string JoinPath(IEnumerable<string> names) {
		return string.Join(" › ", names.Reverse());
	}

	/// <summary>
	/// 行で選んだことを、ファイルに反映します。
	/// </summary>
	/// <param name="option">行</param>
	/// <param name="isSelected">付ける場合は <c>true</c></param>
	private void ApplyOption(AnnotationImportOptionViewModel option, bool? isSelected) {
		if (this._isRefreshing || isSelected is not { } value) {
			return;
		}
		option.Apply(value);
		this.UpdateSummary();
	}

	/// <summary>
	/// 選んでいるファイルをまとめて変え、行の表示も合わせます。
	/// </summary>
	/// <param name="update">ファイルを変える処理</param>
	private void UpdateSelectedFiles(Action<AnnotationImportFileViewModel> update) {
		foreach (var file in this.SelectedFiles.Value) {
			update(file);
		}
		this._isRefreshing = true;
		foreach (var option in this.Options.Value.OfType<AnnotationImportOptionViewModel>()) {
			option.Refresh();
		}
		this._isRefreshing = false;
		this.UpdateSummary();
	}

	/// <summary>
	/// 取り込んだときの件数を数え直します。
	/// </summary>
	private void UpdateSummary() {
		var files = this.Files.Value;
		this.Summary.Value = new(
			files.Count(x => x.IsRateSelected),
			files.Count(x => x.SelectedTags.Count > 0),
			AnnotationTag.CountNewTags(files.SelectMany(x => x.SelectedTags)));
	}
}

/// <summary>
/// 今の選択で取り込んだときの件数。
/// </summary>
/// <param name="RatedFileCount">評価が付くファイルの数</param>
/// <param name="TaggedFileCount">タグが付くファイルの数</param>
/// <param name="NewTagCount">新しく作るタグの数。一緒に作る上の階層のタグも含む</param>
public readonly record struct AnnotationImportSummary(int RatedFileCount, int TaggedFileCount, int NewTagCount);