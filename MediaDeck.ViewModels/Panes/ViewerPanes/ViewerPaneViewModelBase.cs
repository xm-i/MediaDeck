using System.Diagnostics.CodeAnalysis;
using MediaDeck.Common.Base;
using MediaDeck.Common.Extensions;
using MediaDeck.Common.Utilities;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces.MediaItemTypes.Models;
using MediaDeck.Composition.Interfaces.MediaItemTypes.ViewModels;
using MediaDeck.Composition.Interfaces.Services;
using MediaDeck.Composition.Stores.Config.Model;
using MediaDeck.Composition.Stores.State.Model;
using MediaDeck.Core.Models.Files;
using MediaDeck.ViewModels.ImageComparison;

namespace MediaDeck.ViewModels.Panes.ViewerPanes;

/// <summary>
/// 各ビューアペインの基底 ViewModel。
/// 共通のメディアライブラリ参照、検索条件マネージャ、表示設定（アイテムサイズ、オーバーレイ、情報表示）を提供します。
/// </summary>
public abstract class ViewerPaneViewModelBase : ViewModelBase {
	/// <summary>アイテム表示サイズの最小値。</summary>
	public const int MinItemSize = 50;

	/// <summary>アイテム表示サイズの最大値。</summary>
	public const int MaxItemSize = 500;

	private readonly FilesManager _filesManager;
	private readonly ExecutionConfigModel _executionConfig;
	private readonly UiConfigModel _uiConfig;
	private readonly IClipboardService _clipboardService;
	private readonly FileRecycler _fileRecycler;
	private readonly IInternalViewerLauncher _internalViewerLauncher;
	private readonly FileReanalyzer? _fileReanalyzer;
	private readonly TabStateModel _tabState;
	private readonly ImageComparisonViewModel? _comparison;
	private readonly Subject<MediaItemGroupViewModel> _groupJumpRequested = new();

	/// <summary>
	/// <see cref="ViewerPaneViewModelBase"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="viewerType">ビューア種別。</param>
	/// <param name="name">表示名。</param>
	/// <param name="filesManager">ファイルマネージャ。</param>
	/// <param name="mediaContentLibraryViewModel">メディアライブラリ ViewModel。</param>
	/// <param name="searchConditionManagerViewModel">検索条件マネージャ ViewModel。</param>
	/// <param name="tabState">タブ状態モデル。</param>
	/// <param name="executionConfig">外部実行設定モデル。</param>
	/// <param name="uiConfig">UI 設定モデル。</param>
	/// <param name="clipboardService">クリップボード操作サービス。</param>
	/// <param name="fileRecycler">ファイルをごみ箱へ移動するサービス。</param>
	/// <param name="internalViewerLauncher">内部ビューアを開くための窓口。</param>
	/// <param name="fileReanalyzer">ファイルを再解析するサービス（省略可）。</param>
	/// <param name="rateShortcut">数字キーで評価を付ける操作の ViewModel。キーで評価を付けられないビューアでは省略します。</param>
	/// <param name="comparison">画像を並べて比較する画面の ViewModel。複数の画像を選んで比較を始められないビューアでは省略します。</param>
	protected ViewerPaneViewModelBase(
		ViewerType viewerType,
		string name,
		FilesManager filesManager,
		MediaContentLibraryViewModel mediaContentLibraryViewModel,
		SearchConditionManagerViewModel searchConditionManagerViewModel,
		TabStateModel tabState,
		ExecutionConfigModel executionConfig,
		UiConfigModel uiConfig,
		IClipboardService clipboardService,
		FileRecycler fileRecycler,
		IInternalViewerLauncher internalViewerLauncher,
		FileReanalyzer? fileReanalyzer = null,
		RateShortcutViewModel? rateShortcut = null,
		ImageComparisonViewModel? comparison = null) {
		this._filesManager = filesManager;
		this._fileRecycler = fileRecycler;
		this._internalViewerLauncher = internalViewerLauncher;
		this._fileReanalyzer = fileReanalyzer;
		this._tabState = tabState;
		this._executionConfig = executionConfig;
		this._uiConfig = uiConfig;
		this._clipboardService = clipboardService;
		this._comparison = comparison;
		this.ViewerType = viewerType;
		this.Name = name;
		this.IconGlyph = ViewerTypeIcon.GetGlyph(viewerType);
		this.MediaContentLibraryViewModel = mediaContentLibraryViewModel;
		this.SearchConditionManagerViewModel = searchConditionManagerViewModel;
		this.RateShortcut = rateShortcut;

		this.ItemSize = tabState.ViewerState.ItemSize
			.ToTwoWayBindableReactiveProperty(tabState.ViewerState.ItemSize.Value, this.CompositeDisposable)
			.AddTo(this.CompositeDisposable);
		this.ShowOverlay = tabState.ViewerState.ShowOverlay
			.ToTwoWayBindableReactiveProperty(tabState.ViewerState.ShowOverlay.Value, this.CompositeDisposable)
			.AddTo(this.CompositeDisposable);
		this.ShowInfo = tabState.ViewerState.ShowInfo
			.ToTwoWayBindableReactiveProperty(tabState.ViewerState.ShowInfo.Value, this.CompositeDisposable)
			.AddTo(this.CompositeDisposable);
		this.IsGroupJumpPaneOpen = tabState.ViewerState.IsGroupJumpPaneOpen
			.ToTwoWayBindableReactiveProperty(tabState.ViewerState.IsGroupJumpPaneOpen.Value, this.CompositeDisposable)
			.AddTo(this.CompositeDisposable);
		this.GroupJumpPaneWidth = tabState.ViewerState.GroupJumpPaneWidth
			.ToTwoWayBindableReactiveProperty(tabState.ViewerState.GroupJumpPaneWidth.Value, this.CompositeDisposable)
			.AddTo(this.CompositeDisposable);
		this.IsGroupJumpPaneHiddenByWidth = new BindableReactiveProperty<bool>(false).AddTo(this.CompositeDisposable);
		this.ShowGroupJumpButton = mediaContentLibraryViewModel.IsGrouped
			.CombineLatest(this.IsGroupJumpPaneOpen, this.IsGroupJumpPaneHiddenByWidth, (isGrouped, isPaneOpen, isHiddenByWidth) => isGrouped && (!isPaneOpen || isHiddenByWidth))
			.ToBindableReactiveProperty(mediaContentLibraryViewModel.IsGrouped.Value && !this.IsGroupJumpPaneOpen.Value)
			.AddTo(this.CompositeDisposable);
		this.ToggleGroupJumpPaneCommand = new ReactiveCommand().AddTo(this.CompositeDisposable);
		this.ToggleGroupJumpPaneCommand
			.Subscribe(_ => this.IsGroupJumpPaneOpen.Value = !this.IsGroupJumpPaneOpen.Value)
			.AddTo(this.CompositeDisposable);
		this.IsSelected = new BindableReactiveProperty<bool>(false).AddTo(this.CompositeDisposable);
		this._groupJumpRequested.AddTo(this.CompositeDisposable);
	}

	/// <summary>
	/// ビューア種別を取得します。
	/// </summary>
	public ViewerType ViewerType {
		get;
	}

	/// <summary>
	/// ビューア名を取得します。
	/// </summary>
	public string Name {
		get;
	}

	/// <summary>
	/// アイコングリフを取得します。
	/// </summary>
	public string IconGlyph {
		get;
	}

	/// <summary>
	/// このビューアが選択中であるかを取得します。
	/// </summary>
	public BindableReactiveProperty<bool> IsSelected {
		get;
	}

	/// <summary>
	/// メディアライブラリ ViewModel を取得します。
	/// </summary>
	public MediaContentLibraryViewModel MediaContentLibraryViewModel {
		get;
	}

	/// <summary>
	/// 検索条件マネージャ ViewModel を取得します。
	/// </summary>
	public SearchConditionManagerViewModel SearchConditionManagerViewModel {
		get;
	}

	/// <summary>
	/// 数字キーで評価を付ける操作の ViewModel を取得します。キーで評価を付けられないビューア（地図）では <c>null</c> です。
	/// </summary>
	public RateShortcutViewModel? RateShortcut {
		get;
	}

	/// <summary>
	/// アイテム表示サイズを取得します。
	/// </summary>
	public BindableReactiveProperty<int> ItemSize {
		get;
	}

	/// <summary>
	/// オーバーレイ表示設定を取得します。
	/// </summary>
	public BindableReactiveProperty<bool> ShowOverlay {
		get;
	}

	/// <summary>
	/// 情報領域表示設定を取得します。
	/// </summary>
	public BindableReactiveProperty<bool> ShowInfo {
		get;
	}

	/// <summary>
	/// グループジャンプパネルが開いているかどうかを取得します。
	/// </summary>
	public BindableReactiveProperty<bool> IsGroupJumpPaneOpen {
		get;
	}

	/// <summary>
	/// グループジャンプパネルの幅を取得します。
	/// </summary>
	public BindableReactiveProperty<double> GroupJumpPaneWidth {
		get;
	}

	/// <summary>
	/// グループジャンプパネルの開閉を切り替えるコマンドを取得します。
	/// </summary>
	public ReactiveCommand ToggleGroupJumpPaneCommand {
		get;
	}

	/// <summary>
	/// ビューアーの幅が足りず、開く設定のグループ一覧パネルを隠しているかどうかを取得します（値はビューが設定します）。
	/// </summary>
	public BindableReactiveProperty<bool> IsGroupJumpPaneHiddenByWidth {
		get;
	}

	/// <summary>
	/// グループ一覧パネルを出していないとき（閉じているか、幅が足りないとき）、
	/// ビューアー右上にグループへのジャンプボタンを浮かせて出すかどうかを取得します。
	/// </summary>
	public BindableReactiveProperty<bool> ShowGroupJumpButton {
		get;
	}

	/// <summary>
	/// グループ先頭へのジャンプが要求されたときに通知します（ビューアーの View がスクロールする）。
	/// </summary>
	public Observable<MediaItemGroupViewModel> GroupJumpRequested {
		get {
			return this._groupJumpRequested;
		}
	}

	/// <summary>
	/// 指定したグループの先頭へのジャンプを要求します。
	/// </summary>
	/// <param name="group">ジャンプ先のグループ。</param>
	public void RequestGroupJump(MediaItemGroupViewModel group) {
		this._groupJumpRequested.OnNext(group);
	}

	/// <summary>
	/// 指定されたメディアアイテムを削除します。
	/// </summary>
	/// <param name="fileViewModels">削除対象のメディアアイテム。</param>
	/// <returns>非同期タスク。</returns>
	public async Task RemoveFilesAsync(IEnumerable<IMediaItemViewModel> fileViewModels) {
		await this._filesManager.RemoveFilesAsync(fileViewModels.Select(x => x.FileModel));
	}

	/// <summary>
	/// 指定されたメディアアイテムを削除し、現在の検索結果を再読み込みします。
	/// </summary>
	/// <param name="fileViewModels">削除対象のメディアアイテム。</param>
	/// <returns>非同期タスク。</returns>
	public async Task DeleteFilesAndReloadAsync(IEnumerable<IMediaItemViewModel> fileViewModels) {
		await this.RemoveFilesAsync(fileViewModels);
		this.SearchConditionManagerViewModel.Reload();
	}

	/// <summary>
	/// 指定されたメディアアイテムの実ファイルをごみ箱へ移動してデータベースからも削除し、現在の検索結果を再読み込みします。
	/// </summary>
	/// <param name="fileViewModels">対象のメディアアイテム。</param>
	/// <returns>非同期タスク。</returns>
	public async Task MoveToRecycleBinAndReloadAsync(IEnumerable<IMediaItemViewModel> fileViewModels) {
		var removedCount = await this._fileRecycler.MoveToRecycleBinAsync(fileViewModels.Select(x => x.FileModel));
		if (removedCount > 0) {
			this.SearchConditionManagerViewModel.Reload();
		}
	}

	/// <summary>
	/// マウスホイール入力等に応じてアイテム表示サイズを増減させます。
	/// </summary>
	/// <param name="delta">ホイールの変化量。</param>
	public void AdjustItemSize(int delta) {
		const int step = 20;
		this.ItemSize.Value = delta switch {
			> 0 => Math.Min(MaxItemSize, this.ItemSize.Value + step),
			< 0 => Math.Max(MinItemSize, this.ItemSize.Value - step),
			_ => this.ItemSize.Value,
		};
	}

	/// <summary>
	/// 右クリックメニューの「開く」に並べる開き方を取得します。
	/// 既定のプログラム（ダブルクリックで開くもの）を先頭にし、ほかは登録した順に並べます。
	/// </summary>
	/// <param name="file">対象のメディアアイテム。</param>
	/// <returns>開き方の一覧。プログラムを登録していないメディア種別では空。</returns>
	public IReadOnlyList<OpenMenuChoice> GetOpenChoices(IMediaItemViewModel file) {
		ArgumentNullException.ThrowIfNull(file);
		var defaultProgram = this._executionConfig.GetDefaultProgram(file.MediaType);
		return [.. this._executionConfig.GetPrograms(file.MediaType)
			.Select(x => new OpenMenuChoice(x, file.FileModel.OpensInMediaDeck(x), ReferenceEquals(x, defaultProgram)))
			.OrderByDescending(x => x.IsDefault)];
	}

	/// <summary>
	/// 右クリックメニューの「サムネイルの位置から再生」「サムネイルのページから表示」に並べる開き方を取得します。
	/// 「開く」と同じ順に並べます。外部プログラムは、起動引数で開始位置を渡せるものだけを対象にします。
	/// MediaDeck の中で開く方法はいつでも選べるため、登録がなければ最後に加えます。
	/// </summary>
	/// <param name="file">対象のメディアアイテム。</param>
	/// <returns>開き方の一覧。サムネイルの位置を持たないメディア種別では空。</returns>
	public IReadOnlyList<OpenMenuChoice> GetThumbnailPositionChoices(IMediaItemViewModel file) {
		ArgumentNullException.ThrowIfNull(file);
		if (!HasThumbnailPosition(file.MediaType)) {
			return [];
		}
		var choices = this.GetOpenChoices(file);
		// プログラムを登録していないメディア種別は、ダブルクリックでも MediaDeck の中で開く
		return [.. choices
			.Append(new OpenMenuChoice(null, true, choices.Count == 0))
			.Where(x => x.IsInMediaDeck || (x.Program is { } program && file.FileModel.CanPassStartPosition(program)))
			.DistinctBy(x => x.IsInMediaDeck ? null : x.Program)];
	}

	/// <summary>
	/// 右クリックメニューから実行プログラムで開く対象のファイルを決定します。
	/// 外部プログラムでは選択中のファイルをまとめて開き、MediaDeck の中には 1 件しか表示できないため、右クリックしたファイルだけを開きます。
	/// </summary>
	/// <param name="program">実行プログラム設定。</param>
	/// <param name="targetFile">右クリック対象のメディアアイテム。</param>
	/// <returns>開く対象のファイル。</returns>
	public IMediaItemViewModel[] ResolveExecutionTargetFiles(IExecutionProgramObjectModel program, IMediaItemViewModel targetFile) {
		ArgumentNullException.ThrowIfNull(targetFile);
		return targetFile.FileModel.OpensInMediaDeck(program) ? [targetFile] : this.ResolveContextMenuTargetFiles(targetFile);
	}

	/// <summary>
	/// 指定した実行プログラムで対象ファイルを順次実行します。
	/// </summary>
	/// <param name="program">実行プログラム設定。</param>
	/// <param name="files">対象ファイル一覧。</param>
	/// <returns>非同期タスク。</returns>
	public async Task ExecuteFilesAsync(IExecutionProgramObjectModel program, IEnumerable<IMediaItemViewModel> files) {
		foreach (var file in files) {
			await file.ExecuteFileAsync(program);
		}
	}

	/// <summary>
	/// 動画のサムネイルに使ったフレームの再生位置を取得します。
	/// </summary>
	/// <param name="file">対象のメディアアイテム。</param>
	/// <returns>再生位置。動画でない場合や記録がない場合は null。</returns>
	public static TimeSpan? GetThumbnailTime(IMediaItemViewModel file) {
		ArgumentNullException.ThrowIfNull(file);
		if (file.MediaType != MediaType.Video
			|| file.FileModel.ThumbnailTime is not { } seconds
			|| !double.IsFinite(seconds)
			|| seconds < 0) {
			return null;
		}
		return TimeSpan.FromSeconds(seconds);
	}

	/// <summary>
	/// サムネイルに使った位置を取得します。動画は再生位置、PDF はページ番号、アーカイブはエントリ名です。
	/// </summary>
	/// <param name="file">対象のメディアアイテム。</param>
	/// <returns>サムネイルの位置。位置を持たないメディア種別の場合や記録がない場合は null。</returns>
	public static StartPosition? GetThumbnailPosition(IMediaItemViewModel file) {
		ArgumentNullException.ThrowIfNull(file);
		switch (file.MediaType) {
			case MediaType.Video:
				return GetThumbnailTime(file) is { } time ? StartPosition.FromTime(time) : null;
			case MediaType.Pdf:
				return file.FileModel.ThumbnailPage is { } page && page >= 1 ? StartPosition.FromPage(page) : null;
			case MediaType.Archive:
				return file.FileModel.ThumbnailEntry is { Length: > 0 } entry ? StartPosition.FromEntry(entry) : null;
			default:
				return null;
		}
	}

	/// <summary>
	/// サムネイルの位置が分からないときに使う開始位置を取得します。動画は先頭、PDF とアーカイブは 1 ページ目です。
	/// </summary>
	/// <param name="mediaType">メディア種別。</param>
	/// <returns>開始位置。位置を持たないメディア種別の場合は null。</returns>
	public static StartPosition? GetDefaultStartPosition(MediaType mediaType) {
		return mediaType switch {
			MediaType.Video => StartPosition.FromTime(TimeSpan.Zero),
			MediaType.Pdf or MediaType.Archive => StartPosition.FromPage(1),
			_ => null
		};
	}

	/// <summary>
	/// サムネイルの位置を持つメディア種別（動画・PDF・アーカイブ）かどうかを判定します。
	/// </summary>
	/// <param name="mediaType">メディア種別。</param>
	/// <returns>サムネイルの位置を持つ場合は <c>true</c>。</returns>
	public static bool HasThumbnailPosition(MediaType mediaType) {
		return GetDefaultStartPosition(mediaType) is not null;
	}

	/// <summary>
	/// 内部ビューアを重ねて開き、サムネイルの位置から表示します。動画はその位置から再生し、PDF とアーカイブはそのページを表示します。
	/// </summary>
	/// <param name="file">対象のメディアアイテム。</param>
	/// <returns>開いた場合は <c>true</c>。サムネイルの位置を持たない種別の場合や、サムネイルの位置が分からない場合は <c>false</c>。</returns>
	public bool OpenFromThumbnailPosition(IMediaItemViewModel file) {
		ArgumentNullException.ThrowIfNull(file);
		if (GetThumbnailPosition(file) is not { } position) {
			return false;
		}
		var library = this.MediaContentLibraryViewModel;
		library.SelectSingleFile(file);
		if (!this._internalViewerLauncher.TryOpen(file.FileModel)) {
			return false;
		}
		// 詳細ビューアが先に要求を拾わないよう、内部ビューアを重ねて詳細ビューアの表示を外してから要求を置く
		library.PendingPreviewStart.Value = new PreviewStartRequest(file, position);
		return true;
	}

	/// <summary>
	/// 検索条件に合うファイルを一覧で見るために、グリッドに切り替えます。グリッドを隠している場合はリストに切り替えます。
	/// </summary>
	protected void SwitchToFileListViewer() {
		this._tabState.ViewerState.ActiveViewer.Value = this._uiConfig.GetFileListViewer();
	}

	/// <summary>
	/// 指定した実行プログラムで、各ファイルをサムネイルの位置から順次開きます。
	/// サムネイルの位置が分からないファイルは、動画は先頭から、PDF とアーカイブは 1 ページ目から開きます。
	/// 位置を持たない種別のファイルは、位置を指定せずに開きます。
	/// </summary>
	/// <param name="program">実行プログラム設定。</param>
	/// <param name="files">対象ファイル一覧。</param>
	/// <returns>非同期タスク。</returns>
	public static async Task ExecuteFilesFromThumbnailPositionAsync(IExecutionProgramObjectModel program, IEnumerable<IMediaItemViewModel> files) {
		foreach (var file in files) {
			if ((GetThumbnailPosition(file) ?? GetDefaultStartPosition(file.MediaType)) is { } position) {
				await file.ExecuteFileAsync(program, position);
			} else {
				await file.ExecuteFileAsync(program);
			}
		}
	}

	/// <summary>
	/// 指定したファイルを指定パスのアルバムに追加します。
	/// </summary>
	/// <param name="albumPath">追加先アルバムのフルパス。</param>
	/// <param name="targetFiles">対象ファイル一覧。</param>
	/// <returns>非同期タスク。</returns>
	public async Task AddToAlbumAsync(string albumPath, IEnumerable<IMediaItemViewModel> targetFiles) {
		await this.MediaContentLibraryViewModel.AddToAlbumAsync(albumPath, targetFiles);
	}

	/// <summary>
	/// 最近使用したアルバムのパス一覧を取得します。
	/// </summary>
	/// <param name="count">取得件数。</param>
	/// <returns>アルバムパス一覧。</returns>
	public async Task<IReadOnlyList<string>> GetRecentAlbumPathsAsync(int count = 12) {
		return await this.MediaContentLibraryViewModel.GetRecentAlbumPathsAsync(count);
	}

	/// <summary>
	/// 指定されたメディアアイテムのメタデータを更新します。
	/// </summary>
	/// <param name="targetFiles">対象メディアアイテム一覧。</param>
	public void UpdateMetadata(IEnumerable<IMediaItemViewModel> targetFiles) {
		this.MediaContentLibraryViewModel.UpdateMetadata(targetFiles);
	}

	/// <summary>
	/// 指定されたメディアアイテムを再解析します。結果は通知ストリーム経由でインプレース反映されます。
	/// </summary>
	/// <param name="fileViewModels">再解析対象のメディアアイテム。</param>
	/// <returns>非同期タスク。</returns>
	public async Task ReanalyzeFilesAsync(IEnumerable<IMediaItemViewModel> fileViewModels) {
		if (this._fileReanalyzer is null) {
			return;
		}
		await this._fileReanalyzer.ReanalyzeAsync(fileViewModels.Select(x => x.FileModel));
	}

	/// <summary>
	/// 指定されたメディアアイテムの存在するフォルダをエクスプローラーで開きます。
	/// </summary>
	/// <param name="fileViewModel">対象メディアアイテム。</param>
	public void ShowInExplorer(IMediaItemViewModel? fileViewModel) {
		if (fileViewModel is null || string.IsNullOrEmpty(fileViewModel.FilePath)) {
			return;
		}
		if (File.Exists(fileViewModel.FilePath) || Directory.Exists(fileViewModel.FilePath)) {
			ShellUtility.ShowInExplorer(fileViewModel.FilePath);
		}
	}

	/// <summary>
	/// コンテキストメニュー操作の対象となるメディアアイテム配列を解決します。
	/// 対象アイテムが現在の選択一覧に含まれる場合は選択一覧全体を、含まれない場合は対象アイテム単体を返します。
	/// </summary>
	/// <param name="targetFile">右クリック等で指定されたメディアアイテム。</param>
	/// <returns>操作対象となるメディアアイテム配列。</returns>
	public IMediaItemViewModel[] ResolveContextMenuTargetFiles(IMediaItemViewModel? targetFile) {
		if (targetFile is null) {
			return [];
		}
		var selectedFiles = this.MediaContentLibraryViewModel.SelectedFiles.Value;
		if (selectedFiles is { Length: > 0 } && selectedFiles.Contains(targetFile)) {
			return selectedFiles;
		}
		return [targetFile];
	}

	/// <summary>
	/// 指定されたメディアアイテム群を並べて比較できるかどうかを判定します。
	/// </summary>
	/// <param name="targetFiles">比較対象のメディアアイテム一覧。</param>
	/// <returns>比較を始められるビューアで、比較できる組み合わせの場合は <c>true</c>。</returns>
	public bool CanCompareFiles(IReadOnlyCollection<IMediaItemViewModel> targetFiles) {
		return this._comparison is not null && ImageComparisonViewModel.CanCompare(targetFiles);
	}

	/// <summary>
	/// 指定されたメディアアイテム群を、選んだ順ではなく一覧に並んでいる順に並べて比較します。
	/// </summary>
	/// <param name="targetFiles">比較対象のメディアアイテム一覧。</param>
	public void CompareFiles(IReadOnlyCollection<IMediaItemViewModel> targetFiles) {
		var files = this.MediaContentLibraryViewModel.Files;
		this._comparison?.Start([.. targetFiles.OrderBy(files.IndexOf)]);
	}

	/// <summary>
	/// 指定されたメディアアイテム群のファイルパスをクリップボードへコピーします。
	/// 複数ある場合は改行区切りで連結し、大文字・小文字を区別せず重複を排除します。
	/// </summary>
	/// <param name="targetFiles">コピー対象のメディアアイテム一覧。</param>
	public void CopyFilePaths(IEnumerable<IMediaItemViewModel>? targetFiles) {
		var paths = GetDistinctFilePaths(targetFiles);
		if (paths.Length == 0) {
			return;
		}
		this._clipboardService.SetText(string.Join(Environment.NewLine, paths));
	}

	/// <summary>
	/// 指定されたメディアアイテム群を、エクスプローラーへ貼り付けられるファイルとしてクリップボードへコピーします。
	/// 大文字・小文字を区別せず重複を排除します。
	/// </summary>
	/// <param name="targetFiles">コピー対象のメディアアイテム一覧。</param>
	/// <returns>非同期タスク。</returns>
	public async Task CopyFilesAsync(IEnumerable<IMediaItemViewModel>? targetFiles) {
		var paths = GetDistinctFilePaths(targetFiles);
		if (paths.Length == 0) {
			return;
		}
		await this._clipboardService.SetFilesAsync(paths);
	}

	/// <summary>
	/// 指定された画像を、画像としてクリップボードへコピーします。画像以外のメディアでは何もしません。
	/// </summary>
	/// <param name="targetFile">コピー対象のメディアアイテム。</param>
	/// <returns>非同期タスク。</returns>
	public async Task CopyImageAsync(IMediaItemViewModel? targetFile) {
		if (!CanCopyImage(targetFile)) {
			return;
		}
		await this._clipboardService.SetImageAsync(targetFile.FilePath);
	}

	/// <summary>
	/// 指定されたメディアアイテムを画像としてコピーできるかどうかを判定します。
	/// </summary>
	/// <param name="targetFile">判定対象のメディアアイテム。</param>
	/// <returns>パスを持つ画像の場合は <c>true</c>。</returns>
	public static bool CanCopyImage([NotNullWhen(true)] IMediaItemViewModel? targetFile) {
		return targetFile is { MediaType: MediaType.Image } && !string.IsNullOrWhiteSpace(targetFile.FilePath);
	}

	/// <summary>
	/// メディアアイテム群から、空白を除き大文字・小文字を区別せず重複を排除したファイルパス一覧を取得します。
	/// </summary>
	/// <param name="targetFiles">対象のメディアアイテム一覧。</param>
	/// <returns>ファイルパス一覧。</returns>
	public static string[] GetDistinctFilePaths(IEnumerable<IMediaItemViewModel>? targetFiles) {
		if (targetFiles is null) {
			return [];
		}
		return targetFiles
			.Select(x => x.FilePath)
			.Where(x => !string.IsNullOrWhiteSpace(x))
			.Distinct(StringComparer.OrdinalIgnoreCase)
			.ToArray();
	}
}