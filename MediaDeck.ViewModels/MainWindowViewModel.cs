using MediaDeck.Common.Base;
using MediaDeck.Common.Extensions;
using MediaDeck.Composition.Objects;
using MediaDeck.Composition.Stores.State.Model;
using MediaDeck.Core.Stores.State;
using MediaDeck.ViewModels.Controls;
using MediaDeck.ViewModels.Tabs;

namespace MediaDeck.ViewModels;

[Inject(InjectServiceLifetime.Scoped)]
public class MainWindowViewModel : ViewModelBase {
	/// <summary>最後のタブを表す番号。</summary>
	private const int LastTabNumber = 9;

	private readonly IServiceProvider _rootServiceProvider;
	private readonly ITabScopeFactory _tabScopeFactory;
	private readonly WindowStateModel _windowState;
	private readonly RootStateModel _rootState;


	public Guid WindowId {
		get {
			return this._windowState.WindowId;
		}
	}

	public MainWindowViewModel(
		IServiceProvider serviceProvider,
		IStateStore stateStore,
		WindowStateProvider windowStateProvider,
		ITabScopeFactory tabScopeFactory,
		NavigationMenuViewModel navigationMenuViewModel,
		GlobalInfoBarViewModel globalInfoBarViewModel) {
		this._rootServiceProvider = serviceProvider;
		this._tabScopeFactory = tabScopeFactory;
		this.NavigationMenuViewModel = navigationMenuViewModel;
		this.GlobalInfoBarViewModel = globalInfoBarViewModel.AddTo(this.CompositeDisposable);
		this._rootState = stateStore.RootState;

		// 自身のウィンドウの状態を取得（WindowManagerによってセット済み）
		this._windowState = windowStateProvider.State ?? throw new InvalidOperationException("WindowStateModel was not provided to the scope.");

		this.Tabs = this._windowState.TabIds.ToWritableNotifyCollectionChanged(
				tabId => {
					var tabState = this._rootState.Tabs.FirstOrDefault(t => t.TabId == tabId)
						?? throw new InvalidOperationException($"TabStateModel not found for TabId: {tabId}");
					return this._tabScopeFactory.GetOrCreateTabViewModel(tabState);
				},
			(TabViewModel tabViewModel, Guid tabId, ref bool setValue) => {
				setValue = true;
				return tabViewModel.TabState.TabId;
			},
			SynchronizationContextCollectionEventDispatcher.Current).AddTo(this.CompositeDisposable);

		this.SelectedTab = this._windowState.SelectedTabId.ToTwoWayBindableReactiveProperty(
			x => x.HasValue ? this.Tabs.FirstOrDefault(t => t.TabState.TabId == x.Value) : null,
			x => x?.TabState.TabId,
			null,
			this.CompositeDisposable
			);

		// SelectedTabId が未設定または存在しないタブを指している場合は先頭タブへフォールバックする
		if (this.SelectedTab.Value == null) {
			this.SelectedTab.Value = this.Tabs.FirstOrDefault();
		}

		// アクティブになったタブのみ初回ロードを実行する（非アクティブタブは初回選択時まで遅延ロード）
		this.SelectedTab
			.Subscribe(tab => tab?.EnsureLoaded())
			.AddTo(this.CompositeDisposable);

		this.AddTabCommand.Subscribe(x => {
			this.AddTab();
		}).AddTo(this.CompositeDisposable);

		this.CloseTabCommand.Subscribe(this.CloseTab).AddTo(this.CompositeDisposable);

		this.GlobalInfoBarViewModel.SearchAgainCommand.Subscribe(_ => this.SearchAgainInAllTabs()).AddTo(this.CompositeDisposable);
	}

	/// <summary>
	/// タブ一覧
	/// </summary>
	public INotifyCollectionChangedSynchronizedViewList<TabViewModel> Tabs {
		get;
	}

	/// <summary>
	/// 選択中のタブ
	/// </summary>
	public BindableReactiveProperty<TabViewModel?> SelectedTab {
		get;
	}

	public NavigationMenuViewModel NavigationMenuViewModel {
		get;
	}

	/// <summary>
	/// グローバル情報バー ViewModel
	/// </summary>
	public GlobalInfoBarViewModel GlobalInfoBarViewModel {
		get;
	}

	/// <summary>
	/// ウィンドウ活性化コマンド
	/// </summary>
	public ReactiveCommand WindowActivatedCommand {
		get;
	} = new();

	/// <summary>
	/// タブ追加コマンド
	/// </summary>
	public ReactiveCommand AddTabCommand {
		get;
	} = new();

	/// <summary>
	/// タブ終了コマンド
	/// </summary>
	public ReactiveCommand<TabViewModel> CloseTabCommand {
		get;
	} = new();

	/// <summary>
	/// 新しいタブを追加する
	/// </summary>
	public void AddTab() {
		var tabState = this._tabScopeFactory.CreateTabState();

		// 自身のウィンドウのTabIdリストに追加
		this._windowState.TabIds.Add(tabState.TabId);

		// CreateView は同期的であるため、すぐに追加後のタブを取得できる
		var createdTabContext = this.Tabs.FirstOrDefault(x => x.TabState.TabId == tabState.TabId);
		if (createdTabContext != null) {
			this.SelectedTab.Value = createdTabContext;
		}
	}

	/// <summary>
	/// 左から数えた番号のタブを選択します。9 は、タブの数にかかわらず最後のタブです。番号のタブがない場合は何もしません。
	/// </summary>
	/// <param name="number">タブの番号（1～9）。</param>
	public void SelectTabByNumber(int number) {
		var tab = number == LastTabNumber ? this.Tabs.LastOrDefault() : this.Tabs.ElementAtOrDefault(number - 1);
		if (tab is not null) {
			this.SelectedTab.Value = tab;
		}
	}

	/// <summary>
	/// このウィンドウの読み込み済みのタブすべてで検索し直します。未読み込みのタブは、開いたときに検索するため対象にしません。
	/// </summary>
	private void SearchAgainInAllTabs() {
		foreach (var tab in this.Tabs) {
			tab.Content.Value?.Reload();
		}
	}

	/// <summary>
	/// 指定タブを元ウィンドウのTabIdsから削除する（他ウィンドウへ移動用）。
	/// TabStateModelはRootStateModel.Tabsに残したまま、UI上のTabViewModelのみ切り離す。
	/// 移動先ウィンドウで復元した際にDisposedExceptionが出るのを防ぐため、ここではDisposeしない。
	/// </summary>
	/// <param name="tab">削除するタブViewModel</param>
	public void DetachTab(TabViewModel tab) {
		this._windowState.TabIds.Remove(tab.TabState.TabId);

		if (this.SelectedTab.Value == tab) {
			this.SelectedTab.Value = this.Tabs.LastOrDefault();
		}

		// 最後のタブを移動した際、他にウィンドウがあればこのウィンドウを閉じる
		if (((ICollection<TabViewModel>)this.Tabs).Count == 0 && this._rootState.Windows.Count > 1) {
			this._rootState.Windows.Remove(this._windowState);
		}
	}

	/// <summary>
	/// このウィンドウのタブを、指定したウィンドウの指定した位置へ移し、移動先で選択します。
	/// 最後のタブを移した場合、このウィンドウは閉じられます。
	/// </summary>
	/// <param name="tabId">移動するタブID</param>
	/// <param name="targetWindowId">移動先のウィンドウID</param>
	/// <param name="insertIndex">移動先での挿入位置。範囲外の場合は先頭または末尾になる</param>
	/// <returns>移動した場合は <see langword="true"/>。タブや移動先が見つからない場合と、移動先がこのウィンドウの場合は <see langword="false"/></returns>
	public bool MoveTabToWindow(Guid tabId, Guid targetWindowId, int insertIndex) {
		var tab = this.Tabs.FirstOrDefault(x => x.TabState.TabId == tabId);
		var targetWindow = this._rootState.Windows.FirstOrDefault(w => w.WindowId == targetWindowId);
		if (tab == null || targetWindow == null || targetWindow == this._windowState) {
			return false;
		}

		this.DetachTab(tab);
		targetWindow.TabIds.Insert(Math.Clamp(insertIndex, 0, targetWindow.TabIds.Count), tabId);
		targetWindow.SelectedTabId.Value = tabId;
		return true;
	}

	/// <summary>
	/// 指定タブを閉じる
	/// </summary>
	public void CloseTab(TabViewModel tab) {
		this._windowState.TabIds.Remove(tab.TabState.TabId);
		this._rootState.Tabs.Remove(tab.TabState);

		if (this.SelectedTab.Value == tab) {
			this.SelectedTab.Value = this.Tabs.LastOrDefault();
		}

		if (((ICollection<TabViewModel>)this.Tabs).Count > 0) {
			return;
		}

		// 最後のタブを閉じた場合、他にウィンドウがあればこのウィンドウを閉じる。
		// 唯一のウィンドウの場合は、何も操作できない空のウィンドウにならないよう新しいタブを開く
		if (this._rootState.Windows.Count > 1) {
			this._rootState.Windows.Remove(this._windowState);
		} else {
			this.AddTab();
		}
	}

	/// <summary>
	/// このウィンドウのすべてのタブを指定したターゲットウィンドウへ移動（マージ）します。
	/// 移動されたタブは <see cref="RootStateModel.Tabs"/> に維持されたまま、ターゲットウィンドウのタブリストに追加されます。
	/// </summary>
	/// <param name="targetWindowId">移動先のウィンドウID</param>
	/// <returns>移動した場合は <see langword="true"/>。移動先が見つからず、タブがこのウィンドウに残っている場合は <see langword="false"/></returns>
	public bool MoveAllTabsToWindow(Guid targetWindowId) {
		var targetWindow = this._rootState.Windows.FirstOrDefault(w => w.WindowId == targetWindowId);
		if (targetWindow == null) {
			return false;
		}

		var tabIdsToMove = this._windowState.TabIds.ToList();
		this._windowState.TabIds.Clear();

		foreach (var tabId in tabIdsToMove) {
			if (!targetWindow.TabIds.Contains(tabId)) {
				targetWindow.TabIds.Add(tabId);
			}
		}
		return true;
	}

	protected override void Dispose(bool disposing) {
		if (disposing) {
			foreach (var tab in this.Tabs) {
				this._rootState.Tabs.Remove(tab.TabState);
			}
			this.Tabs.Dispose();
		}
		base.Dispose(disposing);
	}

}