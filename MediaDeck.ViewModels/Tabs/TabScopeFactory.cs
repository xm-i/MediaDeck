using System.Collections.Concurrent;
using MediaDeck.Common.Base;
using MediaDeck.Composition.Interfaces;
using MediaDeck.Composition.Interfaces.Tags;
using MediaDeck.Composition.Objects;
using MediaDeck.Composition.Stores.Config.Model;
using MediaDeck.Composition.Stores.State.Model;
using MediaDeck.Core.Models.Files.SearchConditions;
using MediaDeck.Core.Stores.State;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace MediaDeck.ViewModels.Tabs;

/// <summary>
/// タブ固有のDIスコープ生成・初期化・破棄を一元管理するファクトリ実装。
/// <see cref="RootStateModel.Tabs"/> からの削除を監視し、対応する <see cref="TabViewModel"/> とDIスコープを自動的に破棄します。
/// </summary>
[Inject(InjectServiceLifetime.Singleton, typeof(ITabScopeFactory))]
public class TabScopeFactory : DisposableBase, ITabScopeFactory {
	private readonly IServiceProvider _rootServiceProvider;
	private readonly IStateStore _stateStore;
	private readonly UiConfigModel _uiConfig;
	private readonly ILogger<TabScopeFactory> _logger;
	private readonly IStringProvider _stringProvider;
	private readonly ConcurrentDictionary<Guid, TabViewModel> _tabViewModels = new();

	/// <summary>
	/// <see cref="TabScopeFactory"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="rootServiceProvider">ルートサービスプロバイダー</param>
	/// <param name="stateStore">状態ストア</param>
	/// <param name="uiConfig">UI設定モデル</param>
	/// <param name="logger">ロガー</param>
	/// <param name="stringProvider">文字列リソース</param>
	/// <param name="tagsManager">タグの統合を知るためのタグマネージャー</param>
	public TabScopeFactory(
		IServiceProvider rootServiceProvider,
		IStateStore stateStore,
		UiConfigModel uiConfig,
		ILogger<TabScopeFactory> logger,
		IStringProvider stringProvider,
		ITagsManager tagsManager) {
		this._stringProvider = stringProvider;
		this._rootServiceProvider = rootServiceProvider;
		this._stateStore = stateStore;
		this._uiConfig = uiConfig;
		this._logger = logger;

		// RootState.Tabs からタブが削除された際に、対応する ViewModel と DI スコープをリアクティブに破棄する
		this._stateStore.RootState.Tabs.ObserveRemove()
			.Subscribe(x => this.OnTabStateRemoved(x.Value))
			.AddTo(this.CompositeDisposable);

		// まだ読み込んでいないタブは、保存されている検索条件の中の統合されたタグを、統合先のタグに直接付け替える
		// （読み込み済みのタブは、各タブの SearchConditionManager が付け替えて検索し直す）
		tagsManager.TagMerged
			.Subscribe(x => {
				foreach (var tab in this._stateStore.RootState.Tabs) {
					TagSearchCondition.ReplaceMergedTag(tab.SearchState.SearchCondition, x.Source.TagId, x.Target.TagId);
				}
			})
			.AddTo(this.CompositeDisposable);
	}

	/// <inheritdoc />
	public TabStateModel CreateTabState(string? displayName = null) {
		var scope = this._rootServiceProvider.CreateScope();
		try {
			var tabState = scope.ServiceProvider.GetRequiredService<TabStateModel>();

			if (string.IsNullOrWhiteSpace(displayName)) {
				for (var num = 1; true; num++) {
					var candidateName = this._stringProvider.GetString("Tab_DefaultNameFormat", num);
					if (this._stateStore.RootState.Tabs.All(t => t.DisplayName.Value != candidateName)) {
						tabState.DisplayName.Value = candidateName;
						break;
					}
				}
			} else {
				tabState.DisplayName.Value = displayName;
			}

			var defaultTab = this._stateStore.RootState.AppState.DefaultTabState;
			tabState.ApplyDefaultState(defaultTab);

			this._stateStore.RootState.Tabs.Add(tabState);
			return tabState;
		} catch (Exception ex) {
			this._logger.LogError(ex, "新規タブの生成に失敗しました");
			scope.Dispose();
			throw;
		}
	}

	/// <inheritdoc />
	public TabViewModel GetOrCreateTabViewModel(TabStateModel tabState) {
		if (this._tabViewModels.TryGetValue(tabState.TabId, out var existing)) {
			return existing;
		}

		var tabViewModel = new TabViewModel(tabState, this._stateStore, () => this.CreateTabContentViewModel(tabState), this._uiConfig);
		this._tabViewModels[tabState.TabId] = tabViewModel;
		this._logger.LogInformation("TabViewModelを生成しました（遅延ロード待機）: TabId={TabId}", tabState.TabId);

		return tabViewModel;
	}

	/// <inheritdoc />
	public void SavePendingEdits() {
		foreach (var tabViewModel in this._tabViewModels.Values) {
			tabViewModel.Content.Value?.SavePendingEdits();
		}
	}

	/// <summary>
	/// 指定された <see cref="TabStateModel"/> に対応するタブ固有のDIスコープから <see cref="TabContentViewModel"/> を解決・初期化します。
	/// </summary>
	/// <param name="tabState">タブ状態モデル。</param>
	/// <returns>初期化済みの <see cref="TabContentViewModel"/>。</returns>
	private TabContentViewModel CreateTabContentViewModel(TabStateModel tabState) {
		var scopeProvider = tabState.ServiceProvider;

		// 通知コンテキストの初期化（所属するWindowIdを動的に検索）
		var notifContext = scopeProvider.GetRequiredService<NotificationContextProvider>();
		notifContext.TargetWindowIdResolver = () => {
			return this._stateStore.RootState.Windows.FirstOrDefault(w => w.TabIds.Contains(tabState.TabId))?.WindowId;
		};

		// タブ固有のDIスコープから TabContentViewModel を解決
		var contentViewModel = scopeProvider.GetRequiredService<TabContentViewModel>();
		this._logger.LogInformation("TabContentViewModelを生成・初期化しました: TabId={TabId}", tabState.TabId);

		return contentViewModel;
	}

	/// <summary>
	/// <see cref="RootStateModel.Tabs"/> からタブ状態が削除された際に対応する <see cref="TabViewModel"/> とDIスコープを破棄します。
	/// </summary>
	/// <param name="tabState">削除されたタブ状態モデル</param>
	private void OnTabStateRemoved(TabStateModel tabState) {
		if (this._tabViewModels.TryRemove(tabState.TabId, out var viewModel)) {
			try {
				viewModel.Dispose();
			} catch (Exception ex) {
				this._logger.LogError(ex, "TabViewModelの破棄中にエラーが発生しました: TabId={TabId}", tabState.TabId);
			}
		}

		try {
			(tabState.ServiceProvider as IDisposable)?.Dispose();
			this._logger.LogInformation("タブスコープを破棄しました: TabId={TabId}", tabState.TabId);
		} catch (Exception ex) {
			this._logger.LogError(ex, "タブスコープの破棄中にエラーが発生しました: TabId={TabId}", tabState.TabId);
		}
	}

	/// <inheritdoc />
	protected override void Dispose(bool disposing) {
		if (disposing) {
			foreach (var kvp in this._tabViewModels) {
				try {
					kvp.Value.Dispose();
				} catch (Exception ex) {
					this._logger.LogError(ex, "TabViewModelの破棄中にエラーが発生しました: TabId={TabId}", kvp.Key);
				}
			}
			this._tabViewModels.Clear();

			foreach (var tabState in this._stateStore.RootState.Tabs) {
				try {
					(tabState.ServiceProvider as IDisposable)?.Dispose();
				} catch (Exception ex) {
					this._logger.LogError(ex, "タブスコープの破棄中にエラーが発生しました: TabId={TabId}", tabState.TabId);
				}
			}
		}
		base.Dispose(disposing);
	}
}