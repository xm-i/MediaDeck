using System.Globalization;
using MediaDeck.Common.Base;
using MediaDeck.Composition.Interfaces;
using MediaDeck.Core.Models.Tools;

namespace MediaDeck.ViewModels.Panes.StatusPanes;

/// <summary>
/// ステータスバーに表示するバックグラウンドタスク項目。
/// </summary>
public class BackgroundTaskStatusItemViewModel : ViewModelBase {
	/// <summary>
	/// バックグラウンドタスク項目を初期化する。
	/// </summary>
	/// <param name="model">モデル</param>
	/// <param name="stringProvider">文字列リソース</param>
	public BackgroundTaskStatusItemViewModel(BackgroundTaskStatusItemModel model, IStringProvider stringProvider) {
		var runningText = stringProvider.GetString("BackgroundTask_StatusRunning");
		var completedText = stringProvider.GetString("BackgroundTask_StatusCompleted");
		var idleText = stringProvider.GetString("BackgroundTask_StatusIdle");
		this.DisplayName = model.DisplayName;
		this.Description = model.Description;
		this.CompletedCount = model.CompletedCount
			.ThrottleLast(TimeSpan.FromMilliseconds(100))
			.ObserveOnCurrentSynchronizationContext()
			.ToBindableReactiveProperty()
			.AddTo(this.CompositeDisposable);
		this.TargetCount = model.TargetCount
			.ThrottleLast(TimeSpan.FromMilliseconds(100))
			.ObserveOnCurrentSynchronizationContext()
			.ToBindableReactiveProperty()
			.AddTo(this.CompositeDisposable);
		this.IsRunning = this.CompletedCount
			.CombineLatest(this.TargetCount, (completed, target) => target > 0 && completed < target)
			.ToBindableReactiveProperty()
			.AddTo(this.CompositeDisposable);
		// 件数は次の処理が始まるまで残るため、全件終わったタスクは完了として待機中と区別する
		this.IsCompleted = this.CompletedCount
			.CombineLatest(this.TargetCount, (completed, target) => target > 0 && completed >= target)
			.ToBindableReactiveProperty()
			.AddTo(this.CompositeDisposable);
		this.IsIdle = this.TargetCount
			.Select(target => target <= 0)
			.ToBindableReactiveProperty(true)
			.AddTo(this.CompositeDisposable);
		this.ProgressText = this.CompletedCount
			.CombineLatest(this.TargetCount, FormatProgress)
			.ToBindableReactiveProperty(string.Empty)
			.AddTo(this.CompositeDisposable);
		this.PercentText = this.CompletedCount
			.CombineLatest(this.TargetCount, FormatPercent)
			.ToBindableReactiveProperty(FormatPercent(0, 0))
			.AddTo(this.CompositeDisposable);
		this.CompletedValue = this.CompletedCount
			.Select(x => (double)x)
			.ToBindableReactiveProperty()
			.AddTo(this.CompositeDisposable);
		this.TargetValue = this.TargetCount
			.Select(x => (double)x)
			.ToBindableReactiveProperty()
			.AddTo(this.CompositeDisposable);
		this.StatusText = this.IsRunning
			.CombineLatest(this.IsCompleted, (running, completed) => running ? runningText : completed ? completedText : idleText)
			.ToBindableReactiveProperty(idleText)
			.AddTo(this.CompositeDisposable);
		// 再実行処理が無いタスクは、再実行ボタンを常に非表示・無効にする
		var reRun = model.ReRun;
		this.CanReRun = this.IsRunning
			.Select(x => !x && reRun != null)
			.ToBindableReactiveProperty(reRun != null)
			.AddTo(this.CompositeDisposable);
		this.ReRunCommand = this.CanReRun
			.ToReactiveCommand()
			.AddTo(this.CompositeDisposable);
		if (reRun != null) {
			this.ReRunCommand.Subscribe(_ => reRun()).AddTo(this.CompositeDisposable);
		}
		this.CancelCommand = this.IsRunning
			.ToReactiveCommand()
			.AddTo(this.CompositeDisposable);
		if (model.Cancel != null) {
			this.CancelCommand.Subscribe(_ => model.Cancel()).AddTo(this.CompositeDisposable);
		}
		this.CanOpenDetail = (model.CanOpenDetail ?? Observable.Return(false))
			.ObserveOnCurrentSynchronizationContext()
			.ToBindableReactiveProperty()
			.AddTo(this.CompositeDisposable);
	}

	/// <summary>
	/// 表示名
	/// </summary>
	public string DisplayName {
		get;
	}

	/// <summary>
	/// 何をするタスクかの説明。タスク名のツールチップに表示する（説明が無いタスクは <see langword="null"/>）
	/// </summary>
	public string? Description {
		get;
	}

	/// <summary>
	/// 完了件数
	/// </summary>
	public BindableReactiveProperty<long> CompletedCount {
		get;
	}

	/// <summary>
	/// 対象件数
	/// </summary>
	public BindableReactiveProperty<long> TargetCount {
		get;
	}

	/// <summary>
	/// 実行中かどうか
	/// </summary>
	public BindableReactiveProperty<bool> IsRunning {
		get;
	}

	/// <summary>
	/// 対象をすべて処理し終えたかどうか（次の処理が始まるまで維持される）
	/// </summary>
	public BindableReactiveProperty<bool> IsCompleted {
		get;
	}

	/// <summary>
	/// 待機中（処理の対象が無い）かどうか
	/// </summary>
	public BindableReactiveProperty<bool> IsIdle {
		get;
	}

	/// <summary>
	/// 件数の表示テキスト。実行中は「完了件数 / 対象件数」、完了後は対象件数のみ、対象が無い場合は空文字
	/// </summary>
	public BindableReactiveProperty<string> ProgressText {
		get;
	}

	/// <summary>
	/// 進捗率の表示テキスト
	/// </summary>
	public BindableReactiveProperty<string> PercentText {
		get;
	}

	/// <summary>
	/// 実行状態の表示テキスト
	/// </summary>
	public BindableReactiveProperty<string> StatusText {
		get;
	}

	/// <summary>
	/// 再実行できるかどうか（再実行処理があり、かつ実行中でない）
	/// </summary>
	public BindableReactiveProperty<bool> CanReRun {
		get;
	}

	/// <summary>
	/// タスク再実行コマンド
	/// </summary>
	public ReactiveCommand ReRunCommand {
		get;
	}

	/// <summary>
	/// タスクキャンセルコマンド
	/// </summary>
	public ReactiveCommand CancelCommand {
		get;
	}

	/// <summary>
	/// 詳しい進み具合の画面を開けるかどうか（画面が無いタスクは常に false）
	/// </summary>
	public BindableReactiveProperty<bool> CanOpenDetail {
		get;
	}

	/// <summary>
	/// ProgressBar用の完了値
	/// </summary>
	public BindableReactiveProperty<double> CompletedValue {
		get;
	}

	/// <summary>
	/// ProgressBar用の最大値
	/// </summary>
	public BindableReactiveProperty<double> TargetValue {
		get;
	}

	/// <summary>
	/// 件数の表示テキストを作る。
	/// </summary>
	/// <param name="completed">完了件数</param>
	/// <param name="target">対象件数</param>
	/// <returns>件数の表示テキスト（対象が無い場合は空文字）</returns>
	internal static string FormatProgress(long completed, long target) {
		if (target <= 0) {
			return string.Empty;
		}
		var targetText = target.ToString("N0", CultureInfo.CurrentCulture);
		return completed >= target ? targetText : $"{completed.ToString("N0", CultureInfo.CurrentCulture)} / {targetText}";
	}

	/// <summary>
	/// 進捗率の表示テキストを作る。終わる前に 100% と表示しないよう、小数点以下は切り捨てる。
	/// </summary>
	/// <param name="completed">完了件数</param>
	/// <param name="target">対象件数</param>
	/// <returns>進捗率の表示テキスト</returns>
	internal static string FormatPercent(long completed, long target) {
		var percent = target > 0 ? Math.Clamp(completed * 100 / target, 0, 100) : 0;
		return (percent / 100d).ToString("P0", CultureInfo.CurrentCulture);
	}
}