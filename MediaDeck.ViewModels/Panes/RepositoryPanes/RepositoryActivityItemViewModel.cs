using MediaDeck.Common.Base;
using MediaDeck.Composition.Interfaces;
using MediaDeck.Composition.Stores.State.Model;

namespace MediaDeck.ViewModels.Panes.RepositoryPanes;

/// <summary>
/// 左端のアイコンの列に並べる 1 項目の ViewModel。
/// 押すと、対応するリポジトリを左ペインに開きます。すでに開いているときは、左ペインを閉じます。
/// </summary>
public class RepositoryActivityItemViewModel : ViewModelBase {
	/// <summary>
	/// <see cref="RepositoryActivityItemViewModel"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="repository">押したときに開くリポジトリペイン。</param>
	/// <param name="selectedRepository">選択中のリポジトリペイン。</param>
	/// <param name="tabState">タブ状態モデル。</param>
	/// <param name="stringProvider">文字列リソースプロバイダー。</param>
	public RepositoryActivityItemViewModel(
		RepositoryViewModelBase repository,
		Observable<RepositoryViewModelBase> selectedRepository,
		TabStateModel tabState,
		IStringProvider stringProvider) {
		this.Name = repository.Name;
		this.IconGlyph = repository.IconGlyph;
		this.IsOpen = selectedRepository
			.CombineLatest(tabState.IsLeftPaneOpen, (selected, isPaneOpen) => isPaneOpen && selected == repository)
			.ToBindableReactiveProperty()
			.AddTo(this.CompositeDisposable);
		this.ToolTip = this.IsOpen
			.Select(isOpen => isOpen ? stringProvider.GetString("Repository_HidePaneToolTipFormat", repository.Name) : repository.Name)
			.ToBindableReactiveProperty(repository.Name)
			.AddTo(this.CompositeDisposable);
		this.ToggleCommand = new ReactiveCommand().AddTo(this.CompositeDisposable);
		this.ToggleCommand.Subscribe(_ => {
			if (this.IsOpen.Value) {
				tabState.IsLeftPaneOpen.Value = false;
				return;
			}
			// 閉じる前に開いていたリポジトリが一瞬見えないように、切り替えてから開く
			tabState.ActiveRepository.Value = repository.RepositoryType;
			tabState.IsLeftPaneOpen.Value = true;
		}).AddTo(this.CompositeDisposable);
	}

	/// <summary>
	/// リポジトリの表示名を取得します。
	/// </summary>
	public string Name {
		get;
	}

	/// <summary>
	/// アイコン（Segoe Fluent Icons のグリフ文字）を取得します。
	/// </summary>
	public string IconGlyph {
		get;
	}

	/// <summary>
	/// このリポジトリを左ペインに開いているかどうかを取得します。左ペインを閉じているときは、どの項目も <c>false</c> です。
	/// </summary>
	public BindableReactiveProperty<bool> IsOpen {
		get;
	}

	/// <summary>
	/// ツールチップの文言を取得します。開いているときは、押すと閉じることを伝えます。
	/// </summary>
	public BindableReactiveProperty<string> ToolTip {
		get;
	}

	/// <summary>
	/// このリポジトリを左ペインに開くコマンドを取得します。すでに開いているときは、左ペインを閉じます。
	/// </summary>
	public ReactiveCommand ToggleCommand {
		get;
	}
}