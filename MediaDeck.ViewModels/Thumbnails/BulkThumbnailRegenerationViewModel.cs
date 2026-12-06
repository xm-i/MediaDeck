using MediaDeck.Common.Base;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces;
using MediaDeck.Composition.Interfaces.MediaItemTypes;
using MediaDeck.Composition.Interfaces.MediaItemTypes.ViewModels;

namespace MediaDeck.ViewModels.Thumbnails;

/// <summary>
/// 複数アイテムに対する一括サムネイル再生成ウィンドウの ViewModel。
/// 選択アイテム群に含まれる各メディアタイプに対応する <see cref="IBulkThumbnailConfigViewModel"/> を生成し、
/// それぞれの設定に基づいて順次再生成を行う。
/// </summary>
[Inject(InjectServiceLifetime.Transient)]
public class BulkThumbnailRegenerationViewModel : ViewModelBase {
	private readonly IMediaItemTypeService _mediaItemTypeService;
	private readonly IStringProvider _stringProvider;
	private CancellationTokenSource? _cts;

	private readonly ObservableList<BulkThumbnailItemViewModel> _items = [];
	private readonly ObservableList<IBulkThumbnailConfigViewModel> _configViewModels = [];
	private readonly Dictionary<MediaType, IBulkThumbnailConfigViewModel> _configViewModelMap = [];

	/// <summary>
	/// <see cref="BulkThumbnailRegenerationViewModel"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="mediaItemTypeService">メディアアイテム種別サービス</param>
	/// <param name="stringProvider">文字列プロバイダー</param>
	public BulkThumbnailRegenerationViewModel(IMediaItemTypeService mediaItemTypeService, IStringProvider stringProvider) {
		this._mediaItemTypeService = mediaItemTypeService;
		this._stringProvider = stringProvider;

		this.Items = this._items.ToNotifyCollectionChanged(SynchronizationContextCollectionEventDispatcher.Current).AddTo(this.CompositeDisposable);
		this.ConfigViewModels = this._configViewModels.ToNotifyCollectionChanged(SynchronizationContextCollectionEventDispatcher.Current).AddTo(this.CompositeDisposable);
		this.TargetMediaTypesSummary = new BindableReactiveProperty<string>(string.Empty).AddTo(this.CompositeDisposable);
		this.IsRunning = new BindableReactiveProperty<bool>(false).AddTo(this.CompositeDisposable);
		this.IsNotRunning = this.IsRunning
			.Select(running => !running)
			.ToBindableReactiveProperty(true)
			.AddTo(this.CompositeDisposable);
		this.CompletedCount = new BindableReactiveProperty<int>(0).AddTo(this.CompositeDisposable);
		this.TotalCount = new BindableReactiveProperty<int>(0).AddTo(this.CompositeDisposable);

		this.ExecuteCommand = this.IsNotRunning
			.ToReactiveCommand()
			.AddTo(this.CompositeDisposable);
		this.ExecuteCommand.SubscribeAwait(async (_, ct) => await this.ExecuteAsync(), AwaitOperation.Drop).AddTo(this.CompositeDisposable);

		this.CancelCommand = this.IsRunning.ToReactiveCommand().AddTo(this.CompositeDisposable);
		this.CancelCommand.Subscribe(_ => this.Cancel()).AddTo(this.CompositeDisposable);
	}

	/// <summary>
	/// 処理対象アイテム一覧 (左側ペイン用)。
	/// </summary>
	public INotifyCollectionChangedSynchronizedViewList<BulkThumbnailItemViewModel> Items {
		get;
	}

	/// <summary>
	/// 対象メディアタイプの内訳サマリー文字列 (例: "Image (3), Video (2)")。
	/// </summary>
	public BindableReactiveProperty<string> TargetMediaTypesSummary {
		get;
	}

	/// <summary>
	/// 選択アイテムに含まれるメディアタイプ毎の設定 ViewModel 一覧 (右側ペイン用)。
	/// </summary>
	public INotifyCollectionChangedSynchronizedViewList<IBulkThumbnailConfigViewModel> ConfigViewModels {
		get;
	}

	/// <summary>
	/// 実行中フラグ。
	/// </summary>
	public BindableReactiveProperty<bool> IsRunning {
		get;
	}

	/// <summary>
	/// 実行中でないことを示すフラグ。
	/// </summary>
	public BindableReactiveProperty<bool> IsNotRunning {
		get;
	}

	/// <summary>
	/// 完了済み件数。
	/// </summary>
	public BindableReactiveProperty<int> CompletedCount {
		get;
	}

	/// <summary>
	/// 全件数。
	/// </summary>
	public BindableReactiveProperty<int> TotalCount {
		get;
	}

	/// <summary>
	/// 一括再生成実行コマンド。
	/// </summary>
	public ReactiveCommand ExecuteCommand {
		get;
	}

	/// <summary>
	/// 一括再生成キャンセルコマンド。
	/// </summary>
	public ReactiveCommand CancelCommand {
		get;
	}

	/// <summary>
	/// 選択アイテムを登録し、メディアタイプ毎の設定 ViewModel を構築してウィンドウ初期状態をセットアップする。
	/// </summary>
	/// <param name="selectedItems">右クリック時の選択アイテム群。</param>
	public void Initialize(IReadOnlyList<IMediaItemViewModel> selectedItems) {
		if (this.IsRunning.Value) {
			this.Cancel();
		}
		this.ClearItemsAndConfigs();
		this.TargetMediaTypesSummary.Value = string.Empty;
		this.CompletedCount.Value = 0;
		this.TotalCount.Value = 0;
		if (selectedItems.Count == 0) {
			return;
		}

		foreach (var item in selectedItems) {
			this._items.Add(new BulkThumbnailItemViewModel(item, this._stringProvider));
		}
		this.TotalCount.Value = this._items.Count;

		var groups = selectedItems.GroupBy(x => x.MediaType).OrderBy(g => g.Key).ToList();
		this.TargetMediaTypesSummary.Value = string.Join(", ", groups.Select(g => $"{g.Key} ({g.Count()})"));

		foreach (var group in groups) {
			var config = this._mediaItemTypeService.CreateBulkThumbnailConfigViewModel(group.Key);
			this._configViewModelMap[group.Key] = config;
			this._configViewModels.Add(config);
		}
	}

	private void ClearItemsAndConfigs() {
		foreach (var existing in this._items) {
			existing.Dispose();
		}
		this._items.Clear();

		foreach (var config in this._configViewModels) {
			(config as IDisposable)?.Dispose();
		}
		this._configViewModels.Clear();
		this._configViewModelMap.Clear();
	}

	private async Task ExecuteAsync() {
		if (this._items.Count == 0 || this._configViewModelMap.Count == 0) {
			return;
		}

		this._cts?.Dispose();
		this._cts = new CancellationTokenSource();
		var token = this._cts.Token;

		this.IsRunning.Value = true;
		this.CompletedCount.Value = 0;

		try {
			foreach (var item in this._items) {
				item.Status.Value = BulkRegenerationStatus.Pending;
				item.ErrorMessage.Value = null;
			}

			// FolderGroup はフォルダ内アイテムのサムネイルを参照するため、子アイテム更新後に最後へ処理する
			var orderedItems = this._items.OrderBy(x => x.MediaType == MediaType.FolderGroup ? 1 : 0).ToList();

			foreach (var item in orderedItems) {
				try {
					token.ThrowIfCancellationRequested();
					if (item.MediaType == MediaType.Unknown || !this._configViewModelMap.TryGetValue(item.MediaType, out var config)) {
						item.Status.Value = BulkRegenerationStatus.Skipped;
						this.CompletedCount.Value++;
						continue;
					}

					item.Status.Value = BulkRegenerationStatus.Processing;
					await config.ApplyToAsync(item.Target, token);
					item.Status.Value = BulkRegenerationStatus.Completed;
					this.CompletedCount.Value++;
				} catch (OperationCanceledException) {
					item.Status.Value = BulkRegenerationStatus.Pending;
					break;
				} catch (Exception ex) {
					item.Status.Value = BulkRegenerationStatus.Failed;
					item.ErrorMessage.Value = ex.Message;
					this.CompletedCount.Value++;
				}
			}
		} finally {
			this.IsRunning.Value = false;
		}
	}

	private void Cancel() {
		this._cts?.Cancel();
	}

	/// <inheritdoc/>
	protected override void Dispose(bool disposing) {
		if (disposing) {
			this._cts?.Cancel();
			this._cts?.Dispose();
			this._cts = null;
			this.ClearItemsAndConfigs();
		}
		base.Dispose(disposing);
	}
}