using MediaDeck.Common.Base;
using MediaDeck.Common.Utilities;
using MediaDeck.Composition.Interfaces;
using MediaDeck.Composition.Interfaces.MediaItemTypes;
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

	/// <summary>
	/// 重複ファイルグループリスト
	/// </summary>
	public INotifyCollectionChangedSynchronizedViewList<DuplicateFileGroup> DuplicateGroups {
		get;
	}

	/// <summary>
	/// 選択中グループ
	/// </summary>
	public BindableReactiveProperty<DuplicateFileGroup?> SelectedGroup {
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
	/// ハッシュタイプ選択肢
	/// </summary>
	public IEnumerable<DisplayObject<bool>> HashTypeList {
		get;
	}

	/// <summary>
	/// 選択中ハッシュタイプ
	/// </summary>
	public BindableReactiveProperty<DisplayObject<bool>> SelectedHashType {
		get;
	} = new();

	/// <summary>
	/// 検出コマンド
	/// </summary>
	public ReactiveCommand DetectCommand {
		get;
	} = new();

	/// <summary>
	/// <see cref="DuplicateDetectorViewModel"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="detector">重複ファイル検出サービス</param>
	/// <param name="MediaItemTypeService">メディア種別サービス</param>
	/// <param name="stringProvider">文字列リソース</param>
	public DuplicateDetectorViewModel(DuplicateFileDetectorService detector, IMediaItemTypeService MediaItemTypeService, IStringProvider stringProvider) {
		this._detector = detector;
		this.HashTypeList = [
			new DisplayObject<bool>(stringProvider.GetString("DuplicateDetector_HashType_Full"), true),
			new DisplayObject<bool>(stringProvider.GetString("DuplicateDetector_HashType_Pre"), false)
		];
		this._MediaItemTypeService = MediaItemTypeService;

		this.DuplicateGroups = this._detector.DuplicateGroups.ToNotifyCollectionChanged(SynchronizationContextCollectionEventDispatcher.Current).AddTo(this.CompositeDisposable);

		this.IsDetecting = this._detector.IsDetecting.ToBindableReactiveProperty().AddTo(this.CompositeDisposable);
		this.IsCompleted = this._detector.IsCompleted.ToBindableReactiveProperty().AddTo(this.CompositeDisposable);
		this.HasError = this._detector.HasError.ToBindableReactiveProperty().AddTo(this.CompositeDisposable);
		this.DuplicateGroupCount = this._detector.DuplicateGroupCount.ToBindableReactiveProperty().AddTo(this.CompositeDisposable);
		this.DuplicateFileCount = this._detector.DuplicateFileCount.ToBindableReactiveProperty().AddTo(this.CompositeDisposable);

		this.SelectedHashType.Value = this.HashTypeList.First();

		this.SelectedGroup
			.Subscribe(g => {
				var previous = this.SelectedGroupFiles.Value;
				this.SelectedGroupFiles.Value = g == null ? null : this.CreateFileItems(g);
				DisposeFileItems(previous);
			})
			.AddTo(this.CompositeDisposable);


		this.DetectCommand
			.SubscribeAwait(async (_, ct) => {
				await this._detector.DetectDuplicatesAsync(this.SelectedHashType.Value.Value);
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