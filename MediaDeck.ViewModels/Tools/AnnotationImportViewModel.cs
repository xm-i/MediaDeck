using System.Globalization;
using MediaDeck.Common.Base;
using MediaDeck.Composition.Interfaces;
using MediaDeck.Composition.Interfaces.Services;
using MediaDeck.Composition.Objects;
using MediaDeck.Core.Services.AnnotationImport;
using Microsoft.Extensions.Logging;

namespace MediaDeck.ViewModels.Tools;

/// <summary>
/// ほかのソフトがファイルに書き込んだ評価とキーワードを、内容を確かめてから取り込む画面の ViewModel。
/// </summary>
[Inject(InjectServiceLifetime.Transient)]
public class AnnotationImportViewModel : ViewModelBase {
	private readonly AnnotationImportService _importService;
	private readonly IAppNotificationService _notificationService;
	private readonly IStringProvider _stringProvider;
	private readonly ILogger<AnnotationImportViewModel> _logger;
	private readonly Subject<Unit> _scanRequested = new();

	/// <summary>対象のファイルの ID。ライブラリのすべてのファイルを対象にする場合は <c>null</c></summary>
	private IReadOnlyCollection<long>? _targetIds;

	/// <summary>調べている途中の処理を中止するためのもの。調べていない場合は <c>null</c></summary>
	private CancellationTokenSource? _scanCancellation;

	/// <summary>
	/// <see cref="AnnotationImportViewModel"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="importService">評価とキーワードを取り込むサービス</param>
	/// <param name="selection">ファイルごとに、付ける評価とタグを選ぶ画面の ViewModel。この画面と一緒に破棄する</param>
	/// <param name="notificationService">画面を閉じたあとに結果を伝えるための通知サービス</param>
	/// <param name="stringProvider">文字列リソース</param>
	/// <param name="logger">ロガー</param>
	public AnnotationImportViewModel(
		AnnotationImportService importService,
		AnnotationImportSelectionViewModel selection,
		IAppNotificationService notificationService,
		IStringProvider stringProvider,
		ILogger<AnnotationImportViewModel> logger) {
		this._importService = importService;
		this._notificationService = notificationService;
		this._stringProvider = stringProvider;
		this._logger = logger;
		this._scanRequested.AddTo(this.CompositeDisposable);
		this.Selection = selection.AddTo(this.CompositeDisposable);
		this.TargetText = new BindableReactiveProperty<string>(stringProvider.GetString("AnnotationImport_TargetAll")).AddTo(this.CompositeDisposable);
		this.IsScanning = new BindableReactiveProperty<bool>(false).AddTo(this.CompositeDisposable);
		this.IsImporting = new BindableReactiveProperty<bool>(false).AddTo(this.CompositeDisposable);
		this.ProgressValue = new BindableReactiveProperty<double>(0).AddTo(this.CompositeDisposable);
		this.ProgressMaximum = new BindableReactiveProperty<double>(1).AddTo(this.CompositeDisposable);
		this.ProgressText = new BindableReactiveProperty<string>(string.Empty).AddTo(this.CompositeDisposable);
		this.SummaryText = new BindableReactiveProperty<string>(string.Empty).AddTo(this.CompositeDisposable);
		this.SuccessMessage = new BindableReactiveProperty<string>(string.Empty).AddTo(this.CompositeDisposable);
		this.ErrorMessage = new BindableReactiveProperty<string>(string.Empty).AddTo(this.CompositeDisposable);

		this.HasPreview = selection.Files.Select(x => x.Count > 0).ToBindableReactiveProperty(false).AddTo(this.CompositeDisposable);
		this.CanSelect = this.IsImporting.Select(x => !x).ToBindableReactiveProperty(true).AddTo(this.CompositeDisposable);
		// 取り込むボタンを押す前に、何件に付くかを確かめられるようにする
		this.SelectionText = selection.Summary
			.Select(x => this._stringProvider.GetString("AnnotationImport_Selection", FormatNumber(x.RatedFileCount), FormatNumber(x.TaggedFileCount), FormatNumber(x.NewTagCount)))
			.ToBindableReactiveProperty(string.Empty)
			.AddTo(this.CompositeDisposable);

		var isIdle = this.IsScanning.CombineLatest(this.IsImporting, (isScanning, isImporting) => !isScanning && !isImporting);
		this.ScanCommand = isIdle.ToReactiveCommand().AddTo(this.CompositeDisposable);
		this.ScanCommand.Subscribe(_ => this._scanRequested.OnNext(Unit.Default)).AddTo(this.CompositeDisposable);
		this.CancelCommand = this.IsScanning.ToReactiveCommand().AddTo(this.CompositeDisposable);
		this.CancelCommand.Subscribe(_ => this.CancelScan()).AddTo(this.CompositeDisposable);
		this.ImportCommand = isIdle
			.CombineLatest(selection.Summary, (isIdle, x) => isIdle && (x.RatedFileCount > 0 || x.TaggedFileCount > 0))
			.ToReactiveCommand()
			.AddTo(this.CompositeDisposable);
		// 画面を閉じても、始めた取り込みは最後まで行う
		this.ImportCommand.SubscribeAwait(async (_, _) => await this.ImportAsync(), AwaitOperation.Sequential).AddTo(this.CompositeDisposable);
		// 画面を閉じるか、別の対象で開き直すと、調べている途中でもやめる
		this._scanRequested.SubscribeAwait(async (_, ct) => await this.ScanAsync(ct), AwaitOperation.Switch).AddTo(this.CompositeDisposable);
	}

	/// <summary>
	/// 対象の説明を取得します。
	/// </summary>
	public BindableReactiveProperty<string> TargetText {
		get;
	}

	/// <summary>
	/// ファイルを調べている途中かどうかを取得します。
	/// </summary>
	public BindableReactiveProperty<bool> IsScanning {
		get;
	}

	/// <summary>
	/// 取り込んでいる途中かどうかを取得します。
	/// </summary>
	public BindableReactiveProperty<bool> IsImporting {
		get;
	}

	/// <summary>
	/// 調べ終わったファイルの数を取得します。
	/// </summary>
	public BindableReactiveProperty<double> ProgressValue {
		get;
	}

	/// <summary>
	/// 調べるファイルの数を取得します。0 件のときも、進み具合のバーが満ちて見えないように 1 以上にします。
	/// </summary>
	public BindableReactiveProperty<double> ProgressMaximum {
		get;
	}

	/// <summary>
	/// 調べている途中の進み具合の表示を取得します。
	/// </summary>
	public BindableReactiveProperty<string> ProgressText {
		get;
	}

	/// <summary>
	/// ファイルごとに、付ける評価とタグを選ぶ画面の ViewModel を取得します。
	/// </summary>
	public AnnotationImportSelectionViewModel Selection {
		get;
	}

	/// <summary>
	/// 調べた結果（調べた件数・読めなかった件数など）の表示を取得します。まだ調べていない場合は空です。
	/// </summary>
	public BindableReactiveProperty<string> SummaryText {
		get;
	}

	/// <summary>
	/// 取り込めたことを伝えるメッセージを取得します。伝えることがない場合は空です。
	/// </summary>
	public BindableReactiveProperty<string> SuccessMessage {
		get;
	}

	/// <summary>
	/// 直近の操作のエラーメッセージを取得します。エラーがない場合は空です。
	/// </summary>
	public BindableReactiveProperty<string> ErrorMessage {
		get;
	}

	/// <summary>
	/// 取り込めるものが見つかっているかどうかを取得します。
	/// </summary>
	public BindableReactiveProperty<bool> HasPreview {
		get;
	}

	/// <summary>
	/// 付ける評価とタグを選べるかどうかを取得します。取り込んでいる途中は選べません。
	/// </summary>
	public BindableReactiveProperty<bool> CanSelect {
		get;
	}

	/// <summary>
	/// 今選んでいるものを取り込むと、何件のファイルに付くかの表示を取得します。
	/// </summary>
	public BindableReactiveProperty<string> SelectionText {
		get;
	}

	/// <summary>
	/// ファイルを調べるコマンドを取得します。
	/// </summary>
	public ReactiveCommand ScanCommand {
		get;
	}

	/// <summary>
	/// 調べるのをやめるコマンドを取得します。
	/// </summary>
	public ReactiveCommand CancelCommand {
		get;
	}

	/// <summary>
	/// 取り込むコマンドを取得します。
	/// </summary>
	public ReactiveCommand ImportCommand {
		get;
	}

	/// <summary>
	/// 対象を決めます。ファイルを選んでいる場合は、すぐに調べ始めます。取り込んでいる途中は、対象を変えません。
	/// </summary>
	/// <param name="targetIds">対象のファイルの ID。ライブラリのすべてのファイルを対象にする場合は <c>null</c></param>
	public void Initialize(IReadOnlyCollection<long>? targetIds) {
		if (this.IsImporting.Value) {
			return;
		}
		this.CancelScan();
		this.ClearResult();
		this._targetIds = targetIds;
		this.TargetText.Value = targetIds is null
			? this._stringProvider.GetString("AnnotationImport_TargetAll")
			: this.FormatCount("AnnotationImport_TargetSelected", targetIds.Count);
		if (targetIds is not null) {
			this._scanRequested.OnNext(Unit.Default);
		}
	}

	/// <summary>
	/// 調べている途中なら、やめます。
	/// </summary>
	private void CancelScan() {
		this._scanCancellation?.Cancel();
	}

	/// <summary>
	/// ファイルを調べて、取り込みの内容を表示します。
	/// </summary>
	/// <param name="cancellationToken">キャンセルトークン</param>
	private async Task ScanAsync(CancellationToken cancellationToken) {
		using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
		this._scanCancellation = cancellation;
		this.ClearResult();
		this.IsScanning.Value = true;
		try {
			// 進み具合は遅れて届くことがあるため、別の対象を調べ始めたあとに届いたものは表示しない
			var progress = new Progress<AnnotationScanProgress>(x => {
				if (this._scanCancellation == cancellation) {
					this.SetProgress(x);
				}
			});
			var scan = await this._importService.ScanAsync(this._targetIds, progress, cancellation.Token);
			cancellation.Token.ThrowIfCancellationRequested();
			this.ShowScanResult(scan);
		} catch (OperationCanceledException) when (cancellation.IsCancellationRequested) {
			// やめた場合は、調べる前の表示に戻す
		} catch (Exception ex) {
			this._logger.LogError(ex, "ファイルの評価とキーワードを調べられませんでした。");
			if (this._scanCancellation == cancellation && this.DisposeState == DisposeState.NotDisposed) {
				this.ErrorMessage.Value = this._stringProvider.GetString("AnnotationImport_ScanError");
			}
		} finally {
			if (this._scanCancellation == cancellation) {
				this._scanCancellation = null;
				if (this.DisposeState == DisposeState.NotDisposed) {
					this.IsScanning.Value = false;
				}
			}
		}
	}

	/// <summary>
	/// 調べた結果を表示します。
	/// </summary>
	/// <param name="scan">調べた結果</param>
	private void ShowScanResult(AnnotationScanResult scan) {
		var files = this._importService.CreatePreview(scan);
		var summary = new List<string> { this.FormatCount("AnnotationImport_ScanSummary", scan.ScannedCount) };
		if (scan.FailedCount > 0) {
			summary.Add(this.FormatCount("AnnotationImport_ScanFailed", scan.FailedCount));
		}
		if (files.Count == 0) {
			summary.Add(this._stringProvider.GetString("AnnotationImport_Nothing"));
		}
		this.SummaryText.Value = string.Join(Environment.NewLine, summary);
		this.Selection.Show(files);
	}

	/// <summary>
	/// 選んだ内容を取り込み、結果をメッセージで伝えます。取り込んでいる途中に画面が閉じられた場合は、結果を通知で伝えます。
	/// </summary>
	private async Task ImportAsync() {
		if (this.IsImporting.Value) {
			return;
		}
		var selections = this.Selection.GetSelections();
		this.IsImporting.Value = true;
		AnnotationImportResult? result = null;
		try {
			result = await this._importService.ImportAsync(selections);
		} catch (Exception ex) {
			this._logger.LogError(ex, "評価とキーワードを取り込めませんでした。");
		}

		var message = result is null
			? this._stringProvider.GetString("AnnotationImport_ImportError")
			: this._stringProvider.GetString("AnnotationImport_Completed", FormatNumber(result.RatedFileCount), FormatNumber(result.TaggedFileCount));
		if (this.DisposeState != DisposeState.NotDisposed) {
			this._notificationService.Notify(result is null ? AppNotification.Error(message) : AppNotification.Success(message));
			return;
		}
		this.ClearResult();
		(result is null ? this.ErrorMessage : this.SuccessMessage).Value = message;
		this.IsImporting.Value = false;
	}

	/// <summary>
	/// 前の結果を消します。
	/// </summary>
	private void ClearResult() {
		this.Selection.Show([]);
		this.SummaryText.Value = string.Empty;
		this.SuccessMessage.Value = string.Empty;
		this.ErrorMessage.Value = string.Empty;
		this.SetProgress(default);
	}

	/// <summary>
	/// 進み具合を表示します。
	/// </summary>
	/// <param name="progress">進み具合</param>
	private void SetProgress(AnnotationScanProgress progress) {
		this.ProgressMaximum.Value = Math.Max(1, progress.TotalCount);
		this.ProgressValue.Value = progress.ScannedCount;
		this.ProgressText.Value = this._stringProvider.GetString("AnnotationImport_ScanProgress", FormatNumber(progress.ScannedCount), FormatNumber(progress.TotalCount));
	}

	/// <summary>
	/// 件数の入った文言を作ります。
	/// </summary>
	/// <param name="baseKey">複数形のサフィックスを除いたキー</param>
	/// <param name="count">件数</param>
	/// <returns>文言</returns>
	private string FormatCount(string baseKey, int count) {
		return this._stringProvider.GetPluralString(baseKey, count, FormatNumber(count));
	}

	/// <summary>
	/// 件数を桁区切りの文字列にします。
	/// </summary>
	private static string FormatNumber(int count) {
		return count.ToString("N0", CultureInfo.CurrentCulture);
	}
}