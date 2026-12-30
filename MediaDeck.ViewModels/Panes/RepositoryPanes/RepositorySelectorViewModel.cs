using MediaDeck.Common.Base;
using MediaDeck.Composition.Interfaces;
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
	/// <param name="stringProvider">文字列リソースプロバイダー。</param>
	public RepositorySelectorViewModel(
		TabStateModel tabState,
		RepositorySelector repositorySelector,
		FolderRepositoryViewModel folderRepositoryViewModel,
		AlbumRepositoryViewModel albumRepositoryViewModel,
		TagRepositoryViewModel tagRepositoryViewModel,
		ViewHistoryRepositoryViewModel viewHistoryRepositoryViewModel,
		IStringProvider stringProvider) {
		this.FolderRepositoryViewModel = folderRepositoryViewModel;
		this.AlbumRepositoryViewModel = albumRepositoryViewModel;
		this.TagRepositoryViewModel = tagRepositoryViewModel;
		this.ViewHistoryRepositoryViewModel = viewHistoryRepositoryViewModel;

		RepositoryViewModelBase[] repositories = [folderRepositoryViewModel, albumRepositoryViewModel, tagRepositoryViewModel, viewHistoryRepositoryViewModel];

		this.SelectedRepositoryPane = tabState.ActiveRepository
			.Select(type => repositories.FirstOrDefault(x => x.RepositoryType == type) ?? folderRepositoryViewModel)
			.ToBindableReactiveProperty<RepositoryViewModelBase>(folderRepositoryViewModel)
			.AddTo(this.CompositeDisposable);
		this.SelectedRepositoryPane.Subscribe(vm => repositorySelector.SelectedRepository.Value = vm.Model).AddTo(this.CompositeDisposable);
		this.ActivityItems = [.. repositories.Select(x => new RepositoryActivityItemViewModel(x, this.SelectedRepositoryPane, tabState, stringProvider).AddTo(this.CompositeDisposable))];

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
	/// 選択中のリポジトリペイン ViewModel を取得します。左ペインを閉じているときも、次に開くものを返します。
	/// </summary>
	public BindableReactiveProperty<RepositoryViewModelBase> SelectedRepositoryPane {
		get;
	}

	/// <summary>
	/// 左端のアイコンの列に並べる項目を取得します。
	/// </summary>
	public RepositoryActivityItemViewModel[] ActivityItems {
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