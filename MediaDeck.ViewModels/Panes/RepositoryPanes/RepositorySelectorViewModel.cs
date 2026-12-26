using MediaDeck.Common.Base;
using MediaDeck.Common.Extensions;
using MediaDeck.Composition.Stores.State.Model;
using MediaDeck.Core.Models.Repositories;

namespace MediaDeck.ViewModels.Panes.RepositoryPanes;

/// <summary>
/// リポジトリセレクターペインの ViewModel。
/// </summary>
[Inject(InjectServiceLifetime.Scoped)]
public class RepositorySelectorViewModel : ViewModelBase {
	/// <summary>
	/// <see cref="RepositorySelectorViewModel"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="tabState">タブ状態モデル。</param>
	/// <param name="repositorySelector">リポジトリセレクターモデル。</param>
	/// <param name="folderRepositoryViewModel">フォルダリポジトリ ViewModel。</param>
	/// <param name="albumRepositoryViewModel">アルバムリポジトリ ViewModel。</param>
	/// <param name="tagRepositoryViewModel">タグリポジトリ ViewModel。</param>
	/// <param name="viewHistoryRepositoryViewModel">閲覧履歴の ViewModel。</param>
	public RepositorySelectorViewModel(
		TabStateModel tabState,
		RepositorySelector repositorySelector,
		FolderRepositoryViewModel folderRepositoryViewModel,
		AlbumRepositoryViewModel albumRepositoryViewModel,
		TagRepositoryViewModel tagRepositoryViewModel,
		ViewHistoryRepositoryViewModel viewHistoryRepositoryViewModel) {
		this.RepositoryPaneViewModels = [folderRepositoryViewModel, albumRepositoryViewModel, tagRepositoryViewModel, viewHistoryRepositoryViewModel];
		this.FolderRepositoryViewModel = folderRepositoryViewModel;
		this.AlbumRepositoryViewModel = albumRepositoryViewModel;
		this.TagRepositoryViewModel = tagRepositoryViewModel;
		this.ViewHistoryRepositoryViewModel = viewHistoryRepositoryViewModel;

		// Stateと双方向バインドするプロパティの作成
		this.SelectedRepositoryPane = tabState.ActiveRepository.ToTwoWayBindableReactiveProperty<RepositoryType, RepositoryViewModelBase>(
			type => type switch {
				RepositoryType.Folder => folderRepositoryViewModel,
				RepositoryType.Album => albumRepositoryViewModel,
				RepositoryType.Tag => tagRepositoryViewModel,
				RepositoryType.History => viewHistoryRepositoryViewModel,
				_ => folderRepositoryViewModel
			},
			// 画面の切り替えボタンは、表示されるときに選択をいったん外して戻す。外れた瞬間に State を書き換えると、
			// 利用者が切り替えていないのに、新しいタブの既定まで変わってしまうため、今の State のままにする
			vm => vm?.RepositoryType ?? tabState.ActiveRepository.Value,
			folderRepositoryViewModel,
			this.CompositeDisposable
		);

		// Model への反映。選択が外れたときは、選択なしの表示にしないよう、直前のペインを選び直す
		var lastPane = this.SelectedRepositoryPane.Value;
		this.SelectedRepositoryPane.Subscribe(vm => {
			if (vm is null) {
				this.SelectedRepositoryPane.Value = lastPane;
				return;
			}
			lastPane = vm;
			repositorySelector.SelectedRepository.Value = vm.Model;
		}).AddTo(this.CompositeDisposable);

		this.LoadCommand = new ReactiveCommand().AddTo(this.CompositeDisposable);
		this.LoadCommand.SubscribeAwait(async (_, ct) => {
			try {
				await Task.WhenAll(repositorySelector.Repositories.Select(r => r.Load(ct))).ConfigureAwait(false);
			} catch (OperationCanceledException) when (ct.IsCancellationRequested) {
				// 破棄によるキャンセルは無視する
			}
		}, AwaitOperation.Drop, false).AddTo(this.CompositeDisposable);
	}

	/// <summary>
	/// 各リポジトリの読み込みを実行するコマンドを取得します。
	/// </summary>
	public ReactiveCommand LoadCommand {
		get;
	}

	/// <summary>
	/// 選択中のリポジトリペイン ViewModel を取得します。
	/// </summary>
	public BindableReactiveProperty<RepositoryViewModelBase> SelectedRepositoryPane {
		get;
	}

	/// <summary>
	/// 利用可能なリポジトリペイン ViewModel の配列を取得します。
	/// </summary>
	public RepositoryViewModelBase[] RepositoryPaneViewModels {
		get;
	}

	/// <summary>
	/// フォルダリポジトリの ViewModel を取得します。
	/// </summary>
	public FolderRepositoryViewModel FolderRepositoryViewModel {
		get;
	}

	/// <summary>
	/// アルバムリポジトリの ViewModel を取得します。
	/// </summary>
	public AlbumRepositoryViewModel AlbumRepositoryViewModel {
		get;
	}

	/// <summary>
	/// タグリポジトリの ViewModel を取得します。
	/// </summary>
	public TagRepositoryViewModel TagRepositoryViewModel {
		get;
	}

	/// <summary>
	/// 閲覧履歴の ViewModel を取得します。
	/// </summary>
	public ViewHistoryRepositoryViewModel ViewHistoryRepositoryViewModel {
		get;
	}
}