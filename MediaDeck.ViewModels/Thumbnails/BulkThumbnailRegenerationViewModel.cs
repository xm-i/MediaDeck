using System.Globalization;
using MediaDeck.Common.Base;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces;
using MediaDeck.Composition.Interfaces.MediaItemTypes;
using MediaDeck.Composition.Interfaces.MediaItemTypes.ViewModels;
using MediaDeck.Composition.Objects;
using MediaDeck.Core.Services.ThumbnailRegeneration;

namespace MediaDeck.ViewModels.Thumbnails;

/// <summary>
/// 一括サムネイル再生成全体の実行状態。
/// </summary>
public enum BulkRegenerationRunState {
	/// <summary>実行準備完了</summary>
	Ready,
	/// <summary>先に実行した別の一括再生成が終わるのを待っている</summary>
	Waiting,
	/// <summary>実行中</summary>
	Running,
	/// <summary>すべて完了</summary>
	Completed,
	/// <summary>一部失敗を含めて完了</summary>
	CompletedWithErrors,
	/// <summary>キャンセルにより中断</summary>
	Canceled
}

/// <summary>
/// 複数アイテムに対する一括サムネイル再生成ウィンドウの ViewModel。
/// 選択アイテム群に含まれる各メディアタイプに対応する <see cref="IBulkThumbnailConfigViewModel"/> を生成し、
/// それぞれの設定に基づく再生成を <see cref="IThumbnailRegenerationService"/> に依頼する。
/// 再生成はバックグラウンドで行うため、ウィンドウを閉じたり別の対象で開き直したりしても、依頼済みの処理は続く。
/// 離れたあとの進み具合と結果は、<see cref="ShowCurrentRun"/> で表示し直せる。
/// </summary>
[Inject(InjectServiceLifetime.Transient)]
public class BulkThumbnailRegenerationViewModel : ViewModelBase {
	private readonly IMediaItemTypeService _mediaItemTypeService;
	private readonly IStringProvider _stringProvider;
	private readonly IThumbnailRegenerationService _thumbnailRegenerationService;

	/// <summary>
	/// 表示中の実行の進み具合の購読。外しても、依頼済みの再生成は続く。
	/// </summary>
	private readonly SerialDisposable _progressSubscription = new();

	/// <summary>
	/// 表示中の実行で依頼したまとまり。終わったあとも結果を表示している間は保持し、まだ実行していない場合は <see langword="null"/>。
	/// </summary>
	private ThumbnailRegenerationBatch? _batch;

	private readonly ObservableList<BulkThumbnailItemViewModel> _items = [];
	private readonly ObservableList<IBulkThumbnailConfigViewModel> _configViewModels = [];
	private readonly ObservableList<BulkThumbnailConfigSectionViewModel> _configSections = [];
	private readonly Dictionary<MediaType, IBulkThumbnailConfigViewModel> _configViewModelMap = [];

	/// <summary>
	/// <see cref="BulkThumbnailRegenerationViewModel"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="mediaItemTypeService">メディアアイテム種別サービス</param>
	/// <param name="thumbnailRegenerationService">サムネイルを作り直すサービス</param>
	/// <param name="stringProvider">文字列プロバイダー</param>
	public BulkThumbnailRegenerationViewModel(IMediaItemTypeService mediaItemTypeService, IThumbnailRegenerationService thumbnailRegenerationService, IStringProvider stringProvider) {
		this._mediaItemTypeService = mediaItemTypeService;
		this._thumbnailRegenerationService = thumbnailRegenerationService;
		this._stringProvider = stringProvider;
		this._progressSubscription.AddTo(this.CompositeDisposable);

		this.Items = this._items.ToNotifyCollectionChanged(SynchronizationContextCollectionEventDispatcher.Current).AddTo(this.CompositeDisposable);
		this.ConfigViewModels = this._configViewModels.ToNotifyCollectionChanged(SynchronizationContextCollectionEventDispatcher.Current).AddTo(this.CompositeDisposable);
		this.ConfigSections = this._configSections.ToNotifyCollectionChanged(SynchronizationContextCollectionEventDispatcher.Current).AddTo(this.CompositeDisposable);
		this.TargetMediaTypesSummary = new BindableReactiveProperty<string>(string.Empty).AddTo(this.CompositeDisposable);
		this.IsRunning = new BindableReactiveProperty<bool>(false).AddTo(this.CompositeDisposable);
		this.IsNotRunning = this.IsRunning
			.Select(running => !running)
			.ToBindableReactiveProperty(true)
			.AddTo(this.CompositeDisposable);
		this.CompletedCount = new BindableReactiveProperty<int>(0).AddTo(this.CompositeDisposable);
		this.TotalCount = new BindableReactiveProperty<int>(0).AddTo(this.CompositeDisposable);
		this.SucceededCount = new BindableReactiveProperty<int>(0).AddTo(this.CompositeDisposable);
		this.FailedCount = new BindableReactiveProperty<int>(0).AddTo(this.CompositeDisposable);
		this.SkippedCount = new BindableReactiveProperty<int>(0).AddTo(this.CompositeDisposable);
		this.HasSucceededItems = this.SucceededCount
			.Select(count => count > 0)
			.ToBindableReactiveProperty(false)
			.AddTo(this.CompositeDisposable);
		this.HasFailedItems = this.FailedCount
			.Select(count => count > 0)
			.ToBindableReactiveProperty(false)
			.AddTo(this.CompositeDisposable);
		this.HasSkippedItems = this.SkippedCount
			.Select(count => count > 0)
			.ToBindableReactiveProperty(false)
			.AddTo(this.CompositeDisposable);
		this.ProgressMaximum = this.TotalCount
			.Select(total => Math.Max(1, total))
			.ToBindableReactiveProperty(1)
			.AddTo(this.CompositeDisposable);
		this.ProgressPercentageText = this.CompletedCount
			.CombineLatest(this.TotalCount, FormatProgressPercentage)
			.ToBindableReactiveProperty(FormatProgressPercentage(0, 0))
			.AddTo(this.CompositeDisposable);
		this.RunState = new BindableReactiveProperty<BulkRegenerationRunState>(BulkRegenerationRunState.Ready).AddTo(this.CompositeDisposable);
		this.RunStatusText = this.RunState
			.Select(this.GetRunStatusDisplayText)
			.ToBindableReactiveProperty(this.GetRunStatusDisplayText(BulkRegenerationRunState.Ready))
			.AddTo(this.CompositeDisposable);
		this.CurrentProcessingItem = new BindableReactiveProperty<BulkThumbnailItemViewModel?>().AddTo(this.CompositeDisposable);
		this.IncludeReadErrorItems = new BindableReactiveProperty<bool>(false).AddTo(this.CompositeDisposable);
		this.HasReadErrorItems = new BindableReactiveProperty<bool>(false).AddTo(this.CompositeDisposable);
		this.UseCurrentMethod = new BindableReactiveProperty<bool>(true).AddTo(this.CompositeDisposable);
		this.CanEditConfigs = this.IsNotRunning
			.CombineLatest(this.UseCurrentMethod, (notRunning, useCurrent) => notRunning && !useCurrent)
			.ToBindableReactiveProperty(false)
			.AddTo(this.CompositeDisposable);
		this.TargetCountText = this.TotalCount
			.Select(count => this._stringProvider.GetPluralString("BulkThumbnailRegeneration_ItemCountFormat", count))
			.ToBindableReactiveProperty(this._stringProvider.GetPluralString("BulkThumbnailRegeneration_ItemCountFormat", 0))
			.AddTo(this.CompositeDisposable);

		this.ExecuteCommand = this.IsNotRunning
			.CombineLatest(this.TotalCount, (notRunning, total) => notRunning && total > 0)
			.ToReactiveCommand()
			.AddTo(this.CompositeDisposable);
		this.ExecuteCommand.Subscribe(_ => this.Execute()).AddTo(this.CompositeDisposable);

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
	/// 選択アイテムに含まれるメディアタイプ毎の設定セクション一覧 (ヘッダーチップおよび設定カード表示用)。
	/// </summary>
	public INotifyCollectionChangedSynchronizedViewList<BulkThumbnailConfigSectionViewModel> ConfigSections {
		get;
	}

	/// <summary>
	/// 実行中（順番待ちを含む）フラグ。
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
	/// 再生成に成功した件数。
	/// </summary>
	public BindableReactiveProperty<int> SucceededCount {
		get;
	}

	/// <summary>
	/// 再生成に失敗した件数。
	/// </summary>
	public BindableReactiveProperty<int> FailedCount {
		get;
	}

	/// <summary>
	/// スキップされた件数。
	/// </summary>
	public BindableReactiveProperty<int> SkippedCount {
		get;
	}

	/// <summary>
	/// 成功したアイテムが 1 件以上あるかどうか。
	/// </summary>
	public BindableReactiveProperty<bool> HasSucceededItems {
		get;
	}

	/// <summary>
	/// 失敗したアイテムが 1 件以上あるかどうか。
	/// </summary>
	public BindableReactiveProperty<bool> HasFailedItems {
		get;
	}

	/// <summary>
	/// スキップされたアイテムが 1 件以上あるかどうか。
	/// </summary>
	public BindableReactiveProperty<bool> HasSkippedItems {
		get;
	}

	/// <summary>
	/// プログレスバーの最大値 (0 除算や 0 範囲を回避するため最小 1)。
	/// </summary>
	public BindableReactiveProperty<int> ProgressMaximum {
		get;
	}

	/// <summary>
	/// 進捗率の表示文字列 (例: "50%")。
	/// </summary>
	public BindableReactiveProperty<string> ProgressPercentageText {
		get;
	}

	/// <summary>
	/// 全体の実行状態。
	/// </summary>
	public BindableReactiveProperty<BulkRegenerationRunState> RunState {
		get;
	}

	/// <summary>
	/// 全体の実行状態表示テキスト。
	/// </summary>
	public BindableReactiveProperty<string> RunStatusText {
		get;
	}

	/// <summary>
	/// 現在処理中のアイテム。未実行または完了時は <see langword="null"/>。
	/// </summary>
	public BindableReactiveProperty<BulkThumbnailItemViewModel?> CurrentProcessingItem {
		get;
	}

	/// <summary>
	/// フォーマット済みの対象総件数文字列。
	/// </summary>
	public BindableReactiveProperty<string> TargetCountText {
		get;
	}

	/// <summary>
	/// 読み込みエラー状態のアイテムも再生成対象に含めるかどうか（既定はスキップ）。
	/// </summary>
	public BindableReactiveProperty<bool> IncludeReadErrorItems {
		get;
	}

	/// <summary>
	/// 対象アイテムの中に読み込みエラー状態のアイテムが含まれているかどうか。
	/// </summary>
	public BindableReactiveProperty<bool> HasReadErrorItems {
		get;
	}

	/// <summary>
	/// 種別ごとの設定を使わず、今のサムネイルと同じ方法（動画の再生位置・PDF のページ・アーカイブの画像）で作り直すかどうか。
	/// サムネイルのサイズ設定を変えたあとの作り直しを想定し、既定で有効にする。
	/// 別の画像ファイルを指定したサムネイルなど、同じ方法で作り直せないアイテムはスキップする。
	/// </summary>
	public BindableReactiveProperty<bool> UseCurrentMethod {
		get;
	}

	/// <summary>
	/// 種別ごとの設定を編集できるかどうか（実行中でなく、今と同じ方法で作り直す設定でない場合）。
	/// </summary>
	public BindableReactiveProperty<bool> CanEditConfigs {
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
	/// 前の対象の再生成が実行中の場合は表示から外すだけで、処理はバックグラウンドで続ける。
	/// </summary>
	/// <param name="selectedItems">右クリック時の選択アイテム群。</param>
	public void Initialize(IReadOnlyList<IMediaItemViewModel> selectedItems) {
		this.Reset();
		this.SetItems(selectedItems.Select(x => new BulkThumbnailItemViewModel(x, this._stringProvider)));
	}

	/// <summary>
	/// 処理中の一括再生成（なければ最後に終わったもの）の進み具合と結果を表示する。
	/// すでに表示している場合や、一度も実行していない場合は何もしない。
	/// </summary>
	public void ShowCurrentRun() {
		if (this._thumbnailRegenerationService.CurrentBatch.CurrentValue is not { } batch || batch == this._batch) {
			return;
		}
		this.Reset();
		this.SetItems(batch.Items.Select(x => new BulkThumbnailItemViewModel(x.Target, this._stringProvider)));
		this.RestoreSettings(batch);

		var itemMap = batch.Items.Zip(this._items).ToDictionary(x => x.First, x => x.Second);
		this.AttachBatch(batch, itemMap, BulkRegenerationRunState.Running);
		// 購読する前の分を反映する。購読と重なって同じ状態が 2 回届いても、結果の出たアイテムは数え直さない
		foreach (var (source, item) in itemMap) {
			if (source.LatestProgress is { } progress) {
				this.ApplyProgress(item, progress);
			}
		}
	}

	/// <summary>
	/// 表示中の実行から離れ、アイテムと表示を初期状態に戻します。
	/// </summary>
	private void Reset() {
		this.DetachBatch();
		this.IsRunning.Value = false;
		this.ClearItemsAndConfigs();
		this.TargetMediaTypesSummary.Value = string.Empty;
		this.CompletedCount.Value = 0;
		this.TotalCount.Value = 0;
		this.SucceededCount.Value = 0;
		this.FailedCount.Value = 0;
		this.SkippedCount.Value = 0;
		this.RunState.Value = BulkRegenerationRunState.Ready;
		this.CurrentProcessingItem.Value = null;
		this.IncludeReadErrorItems.Value = false;
		this.HasReadErrorItems.Value = false;
		this.UseCurrentMethod.Value = true;
	}

	/// <summary>
	/// 対象のアイテムを一覧に加え、メディアタイプ毎の設定 ViewModel を作ります。
	/// </summary>
	/// <param name="items">対象のアイテム。</param>
	private void SetItems(IEnumerable<BulkThumbnailItemViewModel> items) {
		foreach (var item in items) {
			this._items.Add(item);
		}
		this.TotalCount.Value = this._items.Count;
		this.HasReadErrorItems.Value = this._items.Any(x => x.HasReadError);

		var groups = this._items.GroupBy(x => x.MediaType).OrderBy(g => g.Key).ToList();
		this.TargetMediaTypesSummary.Value = this._stringProvider.JoinList(groups.Select(g => this._stringProvider.FormatParenthesized(
			BulkThumbnailMediaTypeHelper.GetDisplayName(g.Key, this._stringProvider),
			g.Count().ToString("N0", CultureInfo.CurrentCulture))));

		foreach (var group in groups) {
			var config = this._mediaItemTypeService.CreateBulkThumbnailConfigViewModel(group.Key);
			this._configViewModelMap[group.Key] = config;
			this._configViewModels.Add(config);
			this._configSections.Add(new BulkThumbnailConfigSectionViewModel(group.Key, group.Count(), config, this._stringProvider));
		}
	}

	/// <summary>
	/// 実行したときの設定を画面に戻します。
	/// </summary>
	/// <param name="batch">実行したまとまり。</param>
	private void RestoreSettings(ThumbnailRegenerationBatch batch) {
		this.IncludeReadErrorItems.Value = batch.IncludeReadErrorItems;
		foreach (var item in batch.Items.DistinctBy(x => x.Target.MediaType)) {
			// 設定値は種別ごとに共通で、今と同じ方法で作り直す場合はどの種別にもない
			if (item.Settings is { } settings) {
				this.UseCurrentMethod.Value = false;
				this._configViewModelMap[item.Target.MediaType].ApplySettings(settings);
			}
		}
	}

	/// <summary>
	/// アイテムと設定を一覧から外して破棄します。
	/// </summary>
	private void ClearItemsAndConfigs() {
		var items = this._items.ToList();
		var configs = this._configViewModels.ToList();
		this._items.Clear();
		this._configSections.Clear();
		this._configViewModels.Clear();
		this._configViewModelMap.Clear();
		foreach (var item in items) {
			item.Dispose();
		}
		foreach (var config in configs) {
			(config as IDisposable)?.Dispose();
		}
	}

	/// <summary>
	/// 表示中の対象の再生成をバックグラウンドの処理に依頼し、進み具合の表示を始めます。
	/// </summary>
	private void Execute() {
		if (this._items.Count == 0) {
			return;
		}

		this.CompletedCount.Value = 0;
		this.SucceededCount.Value = 0;
		this.FailedCount.Value = 0;
		this.SkippedCount.Value = 0;
		this.CurrentProcessingItem.Value = null;
		foreach (var item in this._items) {
			item.Status.Value = BulkRegenerationStatus.Pending;
			item.ErrorMessage.Value = string.Empty;
		}

		// 一覧の順に処理するため、順序の保証されない Dictionary からではなくリストから渡す
		var settings = this.CreateSettings();
		var targets = this._items.Select(x => KeyValuePair.Create(new ThumbnailRegenerationItem(x.Target, settings.GetValueOrDefault(x.MediaType)), x)).ToList();
		var itemMap = targets.ToDictionary();
		var batch = new ThumbnailRegenerationBatch(targets.Select(x => x.Key), this.IncludeReadErrorItems.Value);
		// 取りこぼしのないよう、依頼する前に購読する
		this.AttachBatch(batch, itemMap, this._thumbnailRegenerationService.HasActiveBatch ? BulkRegenerationRunState.Waiting : BulkRegenerationRunState.Running);
		this._thumbnailRegenerationService.Enqueue(batch);
	}

	/// <summary>
	/// まとまりの進み具合の表示を始めます。
	/// </summary>
	/// <param name="batch">表示するまとまり。</param>
	/// <param name="itemMap">まとまりの対象と画面のアイテムの対応。</param>
	/// <param name="runState">表示を始めるときの実行状態。</param>
	private void AttachBatch(ThumbnailRegenerationBatch batch, Dictionary<ThumbnailRegenerationItem, BulkThumbnailItemViewModel> itemMap, BulkRegenerationRunState runState) {
		this._batch = batch;
		this.RunState.Value = runState;
		this.IsRunning.Value = true;
		this._progressSubscription.Disposable = batch.Progress
			.ObserveOnCurrentSynchronizationContext()
			.Subscribe(
				progress => this.ApplyProgress(itemMap[progress.Item], progress),
				_ => this.FinishRun(batch));
	}

	/// <summary>
	/// 画面の入力から、メディアタイプ毎の設定値を取り出します。
	/// </summary>
	/// <returns>設定値。今と同じ方法で作り直す場合は空。</returns>
	private Dictionary<MediaType, ThumbnailRegenerationSettings> CreateSettings() {
		return this.UseCurrentMethod.Value ? [] : this._configViewModelMap.ToDictionary(x => x.Key, x => x.Value.CreateSettings());
	}

	/// <summary>
	/// 1 件の状態の変化を画面に反映します。すでに結果を反映したアイテムには何もしません。
	/// </summary>
	/// <param name="item">画面のアイテム。</param>
	/// <param name="progress">状態の変化。</param>
	private void ApplyProgress(BulkThumbnailItemViewModel item, ThumbnailRegenerationProgress progress) {
		if (item.Status.Value is not (BulkRegenerationStatus.Pending or BulkRegenerationStatus.Processing)) {
			return;
		}
		switch (progress.Status) {
			case ThumbnailRegenerationStatus.Processing:
				this.RunState.Value = BulkRegenerationRunState.Running;
				this.CurrentProcessingItem.Value = item;
				item.Status.Value = BulkRegenerationStatus.Processing;
				return;
			case ThumbnailRegenerationStatus.Succeeded:
				item.RefreshPreviewThumbnail(progress.ThumbnailFilePath);
				item.Status.Value = BulkRegenerationStatus.Completed;
				this.SucceededCount.Value++;
				break;
			case ThumbnailRegenerationStatus.Skipped:
				item.Status.Value = BulkRegenerationStatus.Skipped;
				this.SkippedCount.Value++;
				break;
			case ThumbnailRegenerationStatus.Failed:
				item.Status.Value = BulkRegenerationStatus.Failed;
				item.ErrorMessage.Value = progress.Exception is { } exception ? this._stringProvider.GetErrorMessage(exception) : string.Empty;
				this.FailedCount.Value++;
				break;
		}
		this.CompletedCount.Value++;
	}

	/// <summary>
	/// 再生成が終わったことを画面に反映します。
	/// </summary>
	/// <param name="batch">終わったまとまり。</param>
	private void FinishRun(ThumbnailRegenerationBatch batch) {
		if (this.CurrentProcessingItem.Value is { } current && current.Status.Value == BulkRegenerationStatus.Processing) {
			// 処理中にキャンセルしたアイテムは、サムネイルが元のままのため未処理に戻す
			current.Status.Value = BulkRegenerationStatus.Pending;
		}
		this.CurrentProcessingItem.Value = null;
		this.RunState.Value = batch.IsCanceled
			? BulkRegenerationRunState.Canceled
			: (batch.FailedCount > 0 ? BulkRegenerationRunState.CompletedWithErrors : BulkRegenerationRunState.Completed);
		this.IsRunning.Value = false;
	}

	/// <summary>
	/// 表示中の実行から離れます。依頼済みの再生成はバックグラウンドで続きます。
	/// </summary>
	private void DetachBatch() {
		this._progressSubscription.Disposable = null;
		this._batch = null;
	}

	private string GetRunStatusDisplayText(BulkRegenerationRunState state) {
		var key = state switch {
			BulkRegenerationRunState.Ready => "BulkThumbnailRegeneration_RunStatus_Ready",
			BulkRegenerationRunState.Waiting => "BulkThumbnailRegeneration_RunStatus_Waiting",
			BulkRegenerationRunState.Running => "BulkThumbnailRegeneration_RunStatus_Running",
			BulkRegenerationRunState.Completed => "BulkThumbnailRegeneration_RunStatus_Completed",
			BulkRegenerationRunState.CompletedWithErrors => "BulkThumbnailRegeneration_RunStatus_CompletedWithErrors",
			BulkRegenerationRunState.Canceled => "BulkThumbnailRegeneration_RunStatus_Canceled",
			_ => "BulkThumbnailRegeneration_RunStatus_Ready"
		};
		return this._stringProvider.GetString(key);
	}

	/// <summary>
	/// 表示中の実行をキャンセルします。別に依頼した再生成は続けます。
	/// </summary>
	private void Cancel() {
		if (this._batch is { } batch) {
			this._thumbnailRegenerationService.Cancel(batch);
		}
	}

	/// <inheritdoc/>
	protected override void Dispose(bool disposing) {
		if (disposing) {
			this.DetachBatch();
			this.ClearItemsAndConfigs();
		}
		base.Dispose(disposing);
	}

	/// <summary>
	/// 進捗率を表示用の文字列にします。% の位置と空白は現在のカルチャに従います（英語・日本語は <c>45%</c>、フランス語・ドイツ語は <c>45 %</c>）。
	/// </summary>
	/// <param name="completed">完了した件数。</param>
	/// <param name="total">全体の件数。</param>
	/// <returns>表示用の文字列。</returns>
	internal static string FormatProgressPercentage(int completed, int total) {
		var percent = total > 0 ? (int)Math.Round(completed * 100.0 / total) : 0;
		return (percent / 100d).ToString("P0", CultureInfo.CurrentCulture);
	}
}