using MediaDeck.Common.Base;
using MediaDeck.Common.Utilities;
using MediaDeck.Composition.Constants;
using MediaDeck.Composition.Interfaces;
using MediaDeck.Composition.Interfaces.MediaItemTypes;
using MediaDeck.Composition.Interfaces.Services;
using MediaDeck.Core.Models.Files;
using MediaDeck.Core.Primitives;
using MediaDeck.Core.Services.DuplicateFileDetector;

namespace MediaDeck.ViewModels.Tools;

/// <summary>
/// 重複検出ウィンドウViewModel
/// </summary>
[Inject(InjectServiceLifetime.Transient)]
public class DuplicateDetectorViewModel : ViewModelBase {
	private readonly DuplicateFileDetectorService _detector;
	private readonly IMediaItemTypeService _MediaItemTypeService;
	private readonly IFilePathService _filePathService;
	private readonly FileRecycler _fileRecycler;
	private readonly ISynchronizedView<DuplicateFileGroup, DuplicateGroupListItem> _groupView;

	/// <summary>
	/// 重複ファイルグループリスト
	/// </summary>
	public INotifyCollectionChangedSynchronizedViewList<DuplicateGroupListItem> DuplicateGroups {
		get;
	}

	/// <summary>
	/// 選択中グループ
	/// </summary>
	public BindableReactiveProperty<DuplicateGroupListItem?> SelectedGroup {
		get;
	} = new();

	/// <summary>
	/// 選択中グループのファイルリスト
	/// </summary>
	public BindableReactiveProperty<IReadOnlyList<DuplicateFileItemViewModel>?> SelectedGroupFiles {
		get;
	} = new();

	/// <summary>
	/// 検出中フラグ
	/// </summary>
	public BindableReactiveProperty<bool> IsDetecting {
		get;
	}

	/// <summary>
	/// 検出完了フラグ
	/// </summary>
	public BindableReactiveProperty<bool> IsCompleted {
		get;
	}

	/// <summary>
	/// 直近の検出が失敗したかどうか
	/// </summary>
	public BindableReactiveProperty<bool> HasError {
		get;
	}

	/// <summary>
	/// 重複グループ数
	/// </summary>
	public BindableReactiveProperty<int> DuplicateGroupCount {
		get;
	}

	/// <summary>
	/// 重複ファイル総数
	/// </summary>
	public BindableReactiveProperty<int> DuplicateFileCount {
		get;
	}

	/// <summary>
	/// 検出結果の要約（グループ数・ファイル数・空けられる容量）。結果が無いときは空文字
	/// </summary>
	public BindableReactiveProperty<string> Summary {
		get;
	}

	/// <summary>
	/// まだ一度も検出していない状態（案内を表示する）かどうか
	/// </summary>
	public BindableReactiveProperty<bool> ShowIntro {
		get;
	}

	/// <summary>
	/// 検出が終わり、重複が見つからなかったかどうか
	/// </summary>
	public BindableReactiveProperty<bool> ShowNoResult {
		get;
	}

	/// <summary>
	/// 検出が終わり、重複が見つかったかどうか
	/// </summary>
	public BindableReactiveProperty<bool> ShowResults {
		get;
	}

	/// <summary>
	/// ハッシュタイプ選択肢
	/// </summary>
	public IEnumerable<DisplayObject<DuplicateDetectionMode>> HashTypeList {
		get;
	}

	/// <summary>
	/// 選択中ハッシュタイプ
	/// </summary>
	public BindableReactiveProperty<DisplayObject<DuplicateDetectionMode>> SelectedHashType {
		get;
	} = new();

	/// <summary>
	/// 「類似」（見た目が似ている画像）を選んでいるかどうか
	/// </summary>
	public BindableReactiveProperty<bool> IsSimilarMode {
		get;
	}

	/// <summary>
	/// 「類似」で似ているとみなす違いの大きさ（知覚ハッシュの違うビット数。大きいほど緩い）
	/// </summary>
	public BindableReactiveProperty<double> SimilarityThreshold {
		get;
	} = new(DuplicateFileDetectorService.DefaultSimilarityThreshold);

	/// <summary>
	/// 検出中に表示する進み具合（「類似」で知覚ハッシュを計算している間は件数も出す）
	/// </summary>
	public BindableReactiveProperty<string> ProgressText {
		get;
	}

	/// <summary>
	/// 検出コマンド
	/// </summary>
	public ReactiveCommand DetectCommand {
		get;
	}

	/// <summary>
	/// <see cref="DuplicateDetectorViewModel"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="detector">重複ファイル検出サービス</param>
	/// <param name="MediaItemTypeService">メディア種別サービス</param>
	/// <param name="stringProvider">文字列リソース</param>
	/// <param name="filePathService">サムネイルなどのパスを解決するサービス</param>
	/// <param name="fileRecycler">ファイルをごみ箱へ移動するサービス</param>
	public DuplicateDetectorViewModel(DuplicateFileDetectorService detector, IMediaItemTypeService MediaItemTypeService, IStringProvider stringProvider, IFilePathService filePathService, FileRecycler fileRecycler) {
		this._detector = detector;
		this._filePathService = filePathService;
		this._fileRecycler = fileRecycler;
		this.HashTypeList = [
			new DisplayObject<DuplicateDetectionMode>(stringProvider.GetString("DuplicateDetector_HashType_Full"), DuplicateDetectionMode.FullHash),
			new DisplayObject<DuplicateDetectionMode>(stringProvider.GetString("DuplicateDetector_HashType_Pre"), DuplicateDetectionMode.PreHash),
			new DisplayObject<DuplicateDetectionMode>(stringProvider.GetString("DuplicateDetector_HashType_Similar"), DuplicateDetectionMode.Similar)
		];
		this._MediaItemTypeService = MediaItemTypeService;

		this._groupView = this._detector.DuplicateGroups
			.CreateView(g => new DuplicateGroupListItem(g, this.ResolveThumbnailUri(g)))
			.AddTo(this.CompositeDisposable);
		this.DuplicateGroups = this._groupView.ToNotifyCollectionChanged(SynchronizationContextCollectionEventDispatcher.Current).AddTo(this.CompositeDisposable);

		this.IsDetecting = this._detector.IsDetecting.ToBindableReactiveProperty().AddTo(this.CompositeDisposable);
		this.IsCompleted = this._detector.IsCompleted.ToBindableReactiveProperty().AddTo(this.CompositeDisposable);
		this.HasError = this._detector.HasError.ToBindableReactiveProperty().AddTo(this.CompositeDisposable);
		this.DuplicateGroupCount = this._detector.DuplicateGroupCount.ToBindableReactiveProperty().AddTo(this.CompositeDisposable);
		this.DuplicateFileCount = this._detector.DuplicateFileCount.ToBindableReactiveProperty().AddTo(this.CompositeDisposable);

		this.Summary = Observable.CombineLatest(
				this._detector.IsCompleted,
				this._detector.DuplicateGroupCount,
				this._detector.DuplicateFileCount,
				this._detector.ReclaimableSize,
				(completed, groups, files, size) => completed && groups > 0
					? stringProvider.GetString("DuplicateDetector_SummaryFormat", groups, files, StringUtility.LongToFileSize(size))
					: string.Empty)
			.ToBindableReactiveProperty(string.Empty)
			.AddTo(this.CompositeDisposable);
		this.ShowIntro = Observable.CombineLatest(
				this._detector.IsDetecting,
				this._detector.IsCompleted,
				this._detector.HasError,
				(detecting, completed, error) => !detecting && !completed && !error)
			.ToBindableReactiveProperty(true)
			.AddTo(this.CompositeDisposable);
		this.ShowNoResult = Observable.CombineLatest(
				this._detector.IsCompleted,
				this._detector.DuplicateGroupCount,
				(completed, groups) => completed && groups == 0)
			.ToBindableReactiveProperty()
			.AddTo(this.CompositeDisposable);
		this.ShowResults = Observable.CombineLatest(
				this._detector.IsCompleted,
				this._detector.DuplicateGroupCount,
				(completed, groups) => completed && groups > 0)
			.ToBindableReactiveProperty()
			.AddTo(this.CompositeDisposable);

		this.SelectedHashType.Value = this.HashTypeList.First();
		this.SelectedHashType.AddTo(this.CompositeDisposable);
		this.SimilarityThreshold.AddTo(this.CompositeDisposable);
		this.IsSimilarMode = this.SelectedHashType
			.Select(x => x?.Value == DuplicateDetectionMode.Similar)
			.ToBindableReactiveProperty(false)
			.AddTo(this.CompositeDisposable);
		this.ProgressText = Observable.CombineLatest(
				this._detector.HashedCount,
				this._detector.HashTargetCount,
				(done, total) => total > 0 && done < total
					? stringProvider.GetString("DuplicateDetector_HashingProgressFormat", done, total)
					: stringProvider.GetString("DuplicateDetector_Detecting"))
			.ObserveOnCurrentSynchronizationContext()
			.ToBindableReactiveProperty(stringProvider.GetString("DuplicateDetector_Detecting"))
			.AddTo(this.CompositeDisposable);

		this.SelectedGroup
			.Subscribe(g => {
				var previous = this.SelectedGroupFiles.Value;
				this.SelectedGroupFiles.Value = g == null ? null : this.CreateFileItems(g.Group);
				DisposeFileItems(previous);
			})
			.AddTo(this.CompositeDisposable);


		// 検出中は検出開始を押せないようにする
		this.DetectCommand = this._detector.IsDetecting.Select(x => !x).ToReactiveCommand().AddTo(this.CompositeDisposable);
		this.DetectCommand
			.SubscribeAwait(async (_, ct) => {
				this.SelectedGroup.Value = null;
				await this._detector.DetectAsync(this.SelectedHashType.Value.Value, (int)Math.Round(this.SimilarityThreshold.Value), ct);
				// 結果が出たら先頭のグループを選び、右側がすぐ埋まるようにする
				this.SelectedGroup.Value = this._groupView.FirstOrDefault();
			}, AwaitOperation.Drop)
			.AddTo(this.CompositeDisposable);
	}

	/// <summary>
	/// Explorerでファイルを表示
	/// </summary>
	public static void ShowInExplorer(string filePath) {
		ShellUtility.ShowInExplorer(filePath);
	}

	/// <summary>
	/// 指定したファイルをごみ箱へ移動してライブラリから外し、検出結果からも外します。
	/// 選んでいたグループが残っていればそのまま、無くなった場合は同じ位置のグループを選び直します。
	/// </summary>
	/// <param name="fileItem">ごみ箱へ移動するファイル</param>
	/// <returns>非同期タスク</returns>
	public async Task MoveToRecycleBinAsync(DuplicateFileItemViewModel fileItem) {
		var id = fileItem.Item.FileModel.Id;
		var removedCount = await this._fileRecycler.MoveToRecycleBinAsync([fileItem.Item.FileModel]);
		if (removedCount == 0) {
			return;
		}

		var selected = this.SelectedGroup.Value;
		var selectedIndex = selected == null ? -1 : this._groupView.ToList().IndexOf(selected);
		var remainingIds = selected?.Group.Files.Select(f => f.MediaItemId).Where(x => x != id).ToHashSet() ?? [];
		this._detector.RemoveFiles([id]);

		var groups = this._groupView.ToList();
		this.SelectedGroup.Value =
			groups.FirstOrDefault(g => g.Group.Files.Any(f => remainingIds.Contains(f.MediaItemId)))
			?? (groups.Count == 0 ? null : groups[Math.Clamp(selectedIndex, 0, groups.Count - 1)]);
	}

	/// <summary>
	/// グループの代表ファイルのサムネイル URI を求めます。サムネイルが無い場合は代替画像を使います。
	/// </summary>
	/// <param name="group">重複グループ</param>
	/// <returns>サムネイルの URI</returns>
	private string ResolveThumbnailUri(DuplicateFileGroup group) {
		var first = group.Files.FirstOrDefault();
		var path = first?.ThumbnailFileName is { } name
			? this._filePathService.GetThumbnailAbsoluteFilePath(name, first.ThumbnailSize)
			: FilePathConstants.NoThumbnailFilePath;
		return Uri.TryCreate(path, UriKind.Absolute, out var uri) ? uri.AbsoluteUri : $"file:///{path}";
	}

	/// <summary>
	/// グループ内のファイルのモデルと ViewModel を生成し、互いに比べて強調する項目を決めた表示用の項目にまとめます。
	/// </summary>
	/// <param name="group">重複グループ</param>
	/// <returns>生成した項目。破棄の責任は呼び出し元にあります。</returns>
	private DuplicateFileItemViewModel[] CreateFileItems(DuplicateFileGroup group) {
		var models = group.Files.Select(this._MediaItemTypeService.CreateMediaItemModelFromRecord).ToArray();
		var rate = DuplicateFileHighlighter.MarkLargest(models.Select(m => m.Rate).ToArray());
		var tagCount = DuplicateFileHighlighter.MarkLargest(models.Select(m => m.Tags.Count).ToArray());
		var usageCount = DuplicateFileHighlighter.MarkLargest(models.Select(m => m.UsageCount).ToArray());
		var oldest = DuplicateFileHighlighter.MarkSmallest(models.Select(m => m.ModifiedTime).ToArray());
		return models
			.Select((m, i) => new DuplicateFileItemViewModel(
				m,
				this._MediaItemTypeService.CreateMediaItemViewModel(m),
				new DuplicateFileHighlight(rate[i], tagCount[i], usageCount[i], oldest[i])))
			.ToArray();
	}

	/// <summary>
	/// 表示を終えたファイル項目をまとめて破棄します。
	/// </summary>
	/// <param name="items">破棄する項目</param>
	private static void DisposeFileItems(IReadOnlyList<DuplicateFileItemViewModel>? items) {
		if (items == null) {
			return;
		}
		foreach (var item in items) {
			item.Dispose();
		}
	}

	/// <inheritdoc/>
	protected override void Dispose(bool disposing) {
		if (disposing) {
			DisposeFileItems(this.SelectedGroupFiles.Value);
		}
		base.Dispose(disposing);
	}
}