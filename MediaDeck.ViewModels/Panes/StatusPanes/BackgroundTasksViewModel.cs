using MediaDeck.Common.Base;
using MediaDeck.Composition.Interfaces;
using MediaDeck.Core.Models.Tools;

namespace MediaDeck.ViewModels.Panes.StatusPanes;

/// <summary>
/// バックグラウンドタスク表示ViewModel。
/// </summary>
[Inject(InjectServiceLifetime.Singleton)]
public class BackgroundTasksViewModel : ViewModelBase {
	private readonly BackgroundTasksModel _model;

	/// <summary>
	/// バックグラウンドタスク表示ViewModelを初期化する。
	/// </summary>
	/// <param name="model">モデル</param>
	/// <param name="stringProvider">文字列リソース</param>
	public BackgroundTasksViewModel(BackgroundTasksModel model, IStringProvider stringProvider) {
		this._model = model;
		var idleText = stringProvider.GetString("BackgroundTask_StatusIdle");

		this.TaskItems = this._model.TaskItems
			.Select(x => new BackgroundTaskStatusItemViewModel(x, stringProvider).AddTo(this.CompositeDisposable))
			.ToList();

		var runningStatusChanged = Observable.Merge(this.TaskItems.Select(x => x.IsRunning.Select(_ => Unit.Default)));
		this.RunningTaskItems = runningStatusChanged
			.Select(_ => this.GetRunningTaskItems())
			.ToBindableReactiveProperty(this.GetRunningTaskItems())
			.AddTo(this.CompositeDisposable);
		this.ActiveTaskCount = runningStatusChanged
			.Select(_ => this.TaskItems.Count(x => x.IsRunning.Value))
			.ToBindableReactiveProperty(this.TaskItems.Count(x => x.IsRunning.Value))
			.AddTo(this.CompositeDisposable);
		this.HasRunningTasks = this.ActiveTaskCount
			.Select(x => x > 0)
			.ToBindableReactiveProperty()
			.AddTo(this.CompositeDisposable);
		this.SummaryText = this.RunningTaskItems
			.Select(items => items.Count switch {
				0 => idleText,
				1 => items[0].DisplayName,
				_ => stringProvider.GetString("Common_TextAndMoreCountFormat", items[0].DisplayName, items.Count - 1)
			})
			.ToBindableReactiveProperty(idleText)
			.AddTo(this.CompositeDisposable);
		this.SummaryPercentText = Observable
			.Merge(this.TaskItems.SelectMany(x => new[] { x.CompletedCount, x.TargetCount }))
			.Select(_ => Unit.Default)
			.Merge(runningStatusChanged)
			.Select(_ => this.GetRunningPercentText())
			.ToBindableReactiveProperty(string.Empty)
			.AddTo(this.CompositeDisposable);
	}

	/// <summary>
	/// ステータス表示用タスク一覧
	/// </summary>
	public IReadOnlyList<BackgroundTaskStatusItemViewModel> TaskItems {
		get;
	}

	/// <summary>
	/// 実行中のタスク一覧
	/// </summary>
	public BindableReactiveProperty<IReadOnlyList<BackgroundTaskStatusItemViewModel>> RunningTaskItems {
		get;
	}

	/// <summary>
	/// 実行中タスク数
	/// </summary>
	public BindableReactiveProperty<int> ActiveTaskCount {
		get;
	}

	/// <summary>
	/// 実行中タスクがあるかどうか
	/// </summary>
	public BindableReactiveProperty<bool> HasRunningTasks {
		get;
	}

	/// <summary>
	/// ステータスバーに表示する概要テキスト。実行中はタスク名（複数あれば残りの件数も）、それ以外は待機中を表す文字列
	/// </summary>
	public BindableReactiveProperty<string> SummaryText {
		get;
	}

	/// <summary>
	/// ステータスバーに表示する、実行中タスク全体の進捗率（実行中のタスクが無い場合は空文字）
	/// </summary>
	public BindableReactiveProperty<string> SummaryPercentText {
		get;
	}

	/// <summary>
	/// 実行中のタスク一覧を取得する。
	/// </summary>
	/// <returns>実行中タスク一覧</returns>
	private IReadOnlyList<BackgroundTaskStatusItemViewModel> GetRunningTaskItems() {
		return [.. this.TaskItems.Where(x => x.IsRunning.Value)];
	}

	/// <summary>
	/// 実行中タスクの件数を合計した進捗率の表示テキストを取得する。
	/// </summary>
	/// <returns>進捗率の表示テキスト（実行中のタスクが無い場合は空文字）</returns>
	private string GetRunningPercentText() {
		var runningItems = this.GetRunningTaskItems();
		return runningItems.Count == 0
			? string.Empty
			: BackgroundTaskStatusItemViewModel.FormatPercent(
				runningItems.Sum(x => x.CompletedCount.Value),
				runningItems.Sum(x => x.TargetCount.Value));
	}
}