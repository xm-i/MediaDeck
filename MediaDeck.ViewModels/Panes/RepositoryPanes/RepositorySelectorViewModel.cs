using MediaDeck.Common.Base;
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
	/// <param name="addressRepositoryViewModel">場所（住所）リポジトリ ViewModel。</param>
	/// <param name="viewHistoryRepositoryViewModel">閲覧履歴の ViewModel。</param>
	public RepositorySelectorViewModel(
		TabStateModel tabState,
		RepositorySelector repositorySelector,
		FolderRepositoryViewModel folderRepositoryViewModel,
		AlbumRepositoryViewModel albumRepositoryViewModel,
		TagRepositoryViewModel tagRepositoryViewModel,
		AddressRepositoryViewModel addressRepositoryViewModel,
		ViewHistoryRepositoryViewModel viewHistoryRepositoryViewModel) {
		this.FolderRepositoryViewModel = folderRepositoryViewModel;
		this.AlbumRepositoryViewModel = albumRepositoryViewModel;
		this.TagRepositoryViewModel = tagRepositoryViewModel;
		this.AddressRepositoryViewModel = addressRepositoryViewModel;
		this.ViewHistoryRepositoryViewModel = viewHistoryRepositoryViewModel;

		this.Repositories = [folderRepositoryViewModel, albumRepositoryViewModel, tagRepositoryViewModel, addressRepositoryViewModel, viewHistoryRepositoryViewModel];

		this.SelectedRepositoryPane = tabState.ActiveRepository
			.Select(type => this.Repositories.FirstOrDefault(x => x.RepositoryType == type) ?? folderRepositoryViewModel)
			.ToBindableReactiveProperty<RepositoryViewModelBase>(folderRepositoryViewModel)
			.AddTo(this.CompositeDisposable);
		this.SelectedRepositoryPane.Subscribe(vm => repositorySelector.SelectedRepository.Value = vm.Model).AddTo(this.CompositeDisposable);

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
	/// 切り替えられるリポジトリペインの ViewModel を、アイコンを並べる順に取得します。
	/// </summary>
	public RepositoryViewModelBase[] Repositories {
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
	/// 場所（住所）リポジトリの ViewModel を取得します。
	/// </summary>
	public AddressRepositoryViewModel AddressRepositoryViewModel {
		get;
	}

	/// <summary>
	/// 閲覧履歴の ViewModel を取得します。
	/// </summary>
	public ViewHistoryRepositoryViewModel ViewHistoryRepositoryViewModel {
		get;
	}
}