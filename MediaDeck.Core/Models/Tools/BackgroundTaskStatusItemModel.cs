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
	/// <param name="description">何をするタスクかの説明（説明が無いタスクは <see langword="null"/>）</param>
	/// <param name="canOpenDetail">詳しい進み具合の画面を開けるかどうか（画面が無いタスクは <see langword="null"/>）</param>
	public BackgroundTaskStatusItemModel(string displayName, ReactiveProperty<long> completedCount, ReactiveProperty<long> targetCount, Action? reRun, Action? cancel = null, string? description = null, Observable<bool>? canOpenDetail = null) {
		this.DisplayName = displayName;
		this.Description = description;
		this.CompletedCount = completedCount;
		this.TargetCount = targetCount;
		this.ReRun = reRun;
		this.Cancel = cancel;
		this.CanOpenDetail = canOpenDetail;
	}

	/// <summary>
	/// <see cref="IBackgroundWorker"/> からバックグラウンドタスク項目Modelを生成する。
	/// 件数はワーカーの <see cref="IBackgroundWorker.CompletedCount"/> / <see cref="IBackgroundWorker.TargetCount"/> を表示し、
	/// キャンセルは <see cref="IBackgroundWorker.Cancel"/> を呼び出す。
	/// </summary>
	/// <param name="displayName">表示名</param>
	/// <param name="worker">表示対象のワーカー</param>
	/// <param name="reRun">再実行処理（再実行できないタスクは <see langword="null"/>）</param>
	/// <param name="description">何をするタスクかの説明（説明が無いタスクは <see langword="null"/>）</param>
	/// <param name="canOpenDetail">詳しい進み具合の画面を開けるかどうか（画面が無いタスクは <see langword="null"/>）</param>
	/// <returns>生成したバックグラウンドタスク項目Model</returns>
	public static BackgroundTaskStatusItemModel FromWorker(string displayName, IBackgroundWorker worker, Action? reRun = null, string? description = null, Observable<bool>? canOpenDetail = null) {
		ArgumentNullException.ThrowIfNull(worker);
		return new BackgroundTaskStatusItemModel(displayName, worker.CompletedCount, worker.TargetCount, reRun, worker.Cancel, description, canOpenDetail);
	}

	/// <summary>
	/// 表示名
	/// </summary>
	public string DisplayName {
		get;
	}

	/// <summary>
	/// 何をするタスクかの説明（説明が無いタスクは <see langword="null"/>）
	/// </summary>
	public string? Description {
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

	/// <summary>
	/// 詳しい進み具合の画面を開けるかどうか（画面が無いタスクは <see langword="null"/>）
	/// </summary>
	public Observable<bool>? CanOpenDetail {
		get;
	}
}