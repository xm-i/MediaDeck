using MediaDeck.Common.Base;

namespace MediaDeck.Core.Models.Tools;

/// <summary>
/// バックグラウンドタスク項目Model。
/// </summary>
public class BackgroundTaskStatusItemModel : ModelBase {
	/// <summary>
	/// バックグラウンドタスク項目Modelを初期化する。
	/// </summary>
	/// <param name="displayName">表示名</param>
	/// <param name="completedCount">完了件数</param>
	/// <param name="targetCount">対象件数</param>
	/// <param name="reRun">再実行処理（再実行できないタスクは <see langword="null"/>）</param>
	/// <param name="cancel">キャンセル処理</param>
	public BackgroundTaskStatusItemModel(string displayName, ReactiveProperty<long> completedCount, ReactiveProperty<long> targetCount, Action? reRun, Action? cancel = null) {
		this.DisplayName = displayName;
		this.CompletedCount = completedCount;
		this.TargetCount = targetCount;
		this.ReRun = reRun;
		this.Cancel = cancel;
	}

	/// <summary>
	/// <see cref="IBackgroundWorker"/> からバックグラウンドタスク項目Modelを生成する。
	/// 件数はワーカーの <see cref="IBackgroundWorker.CompletedCount"/> / <see cref="IBackgroundWorker.TargetCount"/> を表示し、
	/// キャンセルは <see cref="IBackgroundWorker.Cancel"/> を呼び出す。
	/// </summary>
	/// <param name="displayName">表示名</param>
	/// <param name="worker">表示対象のワーカー</param>
	/// <param name="reRun">再実行処理（再実行できないタスクは <see langword="null"/>）</param>
	/// <returns>生成したバックグラウンドタスク項目Model</returns>
	public static BackgroundTaskStatusItemModel FromWorker(string displayName, IBackgroundWorker worker, Action? reRun = null) {
		ArgumentNullException.ThrowIfNull(worker);
		return new BackgroundTaskStatusItemModel(displayName, worker.CompletedCount, worker.TargetCount, reRun, worker.Cancel);
	}

	/// <summary>
	/// 表示名
	/// </summary>
	public string DisplayName {
		get;
	}

	/// <summary>
	/// 完了件数
	/// </summary>
	public ReactiveProperty<long> CompletedCount {
		get;
	}

	/// <summary>
	/// 対象件数
	/// </summary>
	public ReactiveProperty<long> TargetCount {
		get;
	}

	/// <summary>
	/// 再実行処理（再実行できないタスクは <see langword="null"/>）
	/// </summary>
	public Action? ReRun {
		get;
	}

	/// <summary>
	/// キャンセル処理
	/// </summary>
	public Action? Cancel {
		get;
	}
}