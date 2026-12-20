using System.Globalization;
using MediaDeck.Common.Base;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces;
using MediaDeck.Composition.Interfaces.MediaItemTypes;
using MediaDeck.Composition.Interfaces.MediaItemTypes.ViewModels;

namespace MediaDeck.ViewModels.Thumbnails;

/// <summary>
/// 一括サムネイル再生成全体の実行状態。
/// </summary>
public enum BulkRegenerationRunState {
	/// <summary>実行準備完了</summary>
	Ready,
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
/// それぞれの設定に基づいて順次再生成を行う。
/// </summary>
[Inject(InjectServiceLifetime.Transient)]
public class BulkThumbnailRegenerationViewModel : ViewModelBase {
	private readonly IMediaItemTypeService _mediaItemTypeService;
	private readonly IStringProvider _stringProvider;
	private CancellationTokenSource? _cts;

	/// <summary>
	/// 対象の世代。<see cref="Initialize"/> や破棄のたびに進め、実行中の古い処理が新しい状態を書き換えないようにする。
	/// </summary>
	private int _generation;

	private readonly ObservableList<BulkThumbnailItemViewModel> _items = [];
	private readonly ObservableList<IBulkThumbnailConfigViewModel> _configViewModels = [];
	private readonly ObservableList<BulkThumbnailConfigSectionViewModel> _configSections = [];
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
		this.ExecuteCommand.SubscribeAwait(async (_, ct) => await this.ExecuteAsync(), AwaitOperation.Sequential).AddTo(this.CompositeDisposable);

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
	/// </summary>
	/// <param name="selectedItems">右クリック時の選択アイテム群。</param>
	public void Initialize(IReadOnlyList<IMediaItemViewModel> selectedItems) {
		this._generation++;
		if (this.IsRunning.Value) {
			// 実行中の処理はキャンセルし、使用中のアイテムと設定はその処理の終了時に破棄させる
			this.Cancel();
			this.DetachItemsAndConfigs();
			this.IsRunning.Value = false;
		} else {
			this.ClearItemsAndConfigs();
		}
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
		if (selectedItems.Count == 0) {
			return;
		}

		foreach (var item in selectedItems) {
			this._items.Add(new BulkThumbnailItemViewModel(item, this._stringProvider));
		}
		this.TotalCount.Value = this._items.Count;
		this.HasReadErrorItems.Value = selectedItems.Any(x => x.HasReadError);

		var groups = selectedItems.GroupBy(x => x.MediaType).OrderBy(g => g.Key).ToList();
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

	private void ClearItemsAndConfigs() {
		var (items, configs) = this.DetachItemsAndConfigs();
		DisposeItemsAndConfigs(items, configs);
	}

	/// <summary>
	/// アイテムと設定を一覧から外します。破棄は行いません。
	/// </summary>
	/// <returns>外したアイテムと設定。</returns>
	private (List<BulkThumbnailItemViewModel> Items, List<IBulkThumbnailConfigViewModel> Configs) DetachItemsAndConfigs() {
		var items = this._items.ToList();
		var configs = this._configViewModels.ToList();
		this._items.Clear();
		this._configSections.Clear();
		this._configViewModels.Clear();
		this._configViewModelMap.Clear();
		return (items, configs);
	}

	/// <summary>
	/// アイテムと設定を破棄します。
	/// </summary>
	/// <param name="items">破棄するアイテム。</param>
	/// <param name="configs">破棄する設定。</param>
	private static void DisposeItemsAndConfigs(IEnumerable<BulkThumbnailItemViewModel> items, IEnumerable<IBulkThumbnailConfigViewModel> configs) {
		foreach (var item in items) {
			item.Dispose();
		}
		foreach (var config in configs) {
			(config as IDisposable)?.Dispose();
		}
	}

	private async Task ExecuteAsync() {
		if (this._items.Count == 0 || this._configViewModelMap.Count == 0) {
			return;
		}

		this._cts?.Dispose();
		this._cts = new CancellationTokenSource();
		var token = this._cts.Token;
		var generation = this._generation;
		var runItems = this._items.ToList();
		var runConfigs = this._configViewModels.ToList();
		var runConfigMap = new Dictionary<MediaType, IBulkThumbnailConfigViewModel>(this._configViewModelMap);
		var useCurrentMethod = this.UseCurrentMethod.Value;

		this.IsRunning.Value = true;
		this.CompletedCount.Value = 0;
		this.SucceededCount.Value = 0;
		this.FailedCount.Value = 0;
		this.SkippedCount.Value = 0;
		this.RunState.Value = BulkRegenerationRunState.Running;
		this.CurrentProcessingItem.Value = null;

		var wasCanceled = false;

		try {
			foreach (var item in runItems) {
				item.Status.Value = BulkRegenerationStatus.Pending;
				item.ErrorMessage.Value = null;
			}

			// FolderGroup はフォルダ内アイテムのサムネイルを参照するため、子アイテム更新後に最後へ処理する
			var orderedItems = runItems.OrderBy(x => x.MediaType == MediaType.FolderGroup ? 1 : 0).ToList();

			foreach (var item in orderedItems) {
				// 実行中に別の対象で初期化された場合、古いアイテムの処理は打ち切る
				if (generation != this._generation) {
					wasCanceled = true;
					break;
				}
				try {
					token.ThrowIfCancellationRequested();
					if (item.MediaType == MediaType.Unknown
						|| (item.Target.HasReadError && !this.IncludeReadErrorItems.Value)
						|| !runConfigMap.TryGetValue(item.MediaType, out var config)) {
						item.Status.Value = BulkRegenerationStatus.Skipped;
						this.SkippedCount.Value++;
						this.CompletedCount.Value++;
						continue;
					}

					this.CurrentProcessingItem.Value = item;
					item.Status.Value = BulkRegenerationStatus.Processing;
					var applied = await ApplyAsync(config, item.Target, useCurrentMethod, token);
					if (generation != this._generation) {
						// 処理中に初期化・破棄された場合は、新しい状態の件数を書き換えない
						wasCanceled = true;
						break;
					}
					if (!applied) {
						// 別の画像ファイルを指定したサムネイルなど、同じ方法で作り直せないアイテム
						item.Status.Value = BulkRegenerationStatus.Skipped;
						this.SkippedCount.Value++;
						this.CompletedCount.Value++;
						continue;
					}
					item.RefreshPreviewThumbnail();
					item.Status.Value = BulkRegenerationStatus.Completed;
					this.SucceededCount.Value++;
					this.CompletedCount.Value++;
				} catch (OperationCanceledException) {
					item.Status.Value = BulkRegenerationStatus.Pending;
					wasCanceled = true;
					break;
				} catch (Exception ex) {
					if (generation != this._generation) {
						wasCanceled = true;
						break;
					}
					item.Status.Value = BulkRegenerationStatus.Failed;
					item.ErrorMessage.Value = this._stringProvider.GetErrorMessage(ex);
					this.FailedCount.Value++;
					this.CompletedCount.Value++;
				}
			}
		} finally {
			if (generation == this._generation) {
				this.CurrentProcessingItem.Value = null;
				this.IsRunning.Value = false;
				this.RunState.Value = wasCanceled
					? BulkRegenerationRunState.Canceled
					: (this.FailedCount.Value > 0 ? BulkRegenerationRunState.CompletedWithErrors : BulkRegenerationRunState.Completed);
			} else {
				// 実行中に初期化・破棄された場合、この処理で使っていたアイテムと設定は一覧から外れているため、ここで破棄する
				DisposeItemsAndConfigs(runItems, runConfigs);
			}
		}
	}

	/// <summary>
	/// 1 件のサムネイルを作り直します。
	/// </summary>
	/// <param name="config">対象のメディアタイプの設定。</param>
	/// <param name="target">対象メディアアイテム。</param>
	/// <param name="useCurrentMethod">今のサムネイルと同じ方法で作り直す場合は true、設定の値で作り直す場合は false。</param>
	/// <param name="cancellationToken">キャンセルトークン。</param>
	/// <returns>作り直した場合は true。同じ方法で作り直せずスキップした場合は false。</returns>
	private static async Task<bool> ApplyAsync(IBulkThumbnailConfigViewModel config, IMediaItemViewModel target, bool useCurrentMethod, CancellationToken cancellationToken) {
		if (useCurrentMethod) {
			return await config.ApplyCurrentMethodAsync(target, cancellationToken);
		}
		await config.ApplyToAsync(target, cancellationToken);
		return true;
	}

	private string GetRunStatusDisplayText(BulkRegenerationRunState state) {
		var key = state switch {
			BulkRegenerationRunState.Ready => "BulkThumbnailRegeneration_RunStatus_Ready",
			BulkRegenerationRunState.Running => "BulkThumbnailRegeneration_RunStatus_Running",
			BulkRegenerationRunState.Completed => "BulkThumbnailRegeneration_RunStatus_Completed",
			BulkRegenerationRunState.CompletedWithErrors => "BulkThumbnailRegeneration_RunStatus_CompletedWithErrors",
			BulkRegenerationRunState.Canceled => "BulkThumbnailRegeneration_RunStatus_Canceled",
			_ => "BulkThumbnailRegeneration_RunStatus_Ready"
		};
		return this._stringProvider.GetString(key);
	}

	private void Cancel() {
		this._cts?.Cancel();
	}

	/// <inheritdoc/>
	protected override void Dispose(bool disposing) {
		if (disposing) {
			this._generation++;
			var wasRunning = this.IsRunning.Value;
			this._cts?.Cancel();
			if (wasRunning) {
				// 実行中の処理が終了時に破棄するため、ここでは一覧から外すだけにする
				this.DetachItemsAndConfigs();
			} else {
				this._cts?.Dispose();
				this._cts = null;
				this.ClearItemsAndConfigs();
			}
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