using MediaDeck.Common.Extensions;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces;
using MediaDeck.Composition.Stores.State.Model;
using MediaDeck.Core.Models.Files.SearchConditions;
using MediaDeck.Core.Models.Repositories;
using MediaDeck.Core.Models.Repositories.Objects;
using MediaDeck.ViewModels.Panes.ViewerPanes;

namespace MediaDeck.ViewModels.Panes.RepositoryPanes;

/// <summary>
/// 場所（住所）リポジトリペインの ViewModel。
/// </summary>
[Inject(InjectServiceLifetime.Scoped)]
public class AddressRepositoryViewModel : RepositoryViewModelBase {
	private readonly AddressRepository _addressRepository;
	private readonly IStringProvider _stringProvider;
	private readonly SearchConditionManagerViewModel? _searchConditionManagerViewModel;

	/// <summary>
	/// <see cref="AddressRepositoryViewModel"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="addressRepository">場所（住所）リポジトリモデル。</param>
	/// <param name="stringProvider">文字列リソースプロバイダー。</param>
	/// <param name="searchConditionManagerViewModel">検索条件マネージャ ViewModel。</param>
	public AddressRepositoryViewModel(
		AddressRepository addressRepository,
		IStringProvider stringProvider,
		SearchConditionManagerViewModel? searchConditionManagerViewModel = null)
		: base(RepositoryType.Address, stringProvider.GetString("Repository_Tab_Address"), addressRepository) {
		this._addressRepository = addressRepository;
		this._stringProvider = stringProvider;
		this._searchConditionManagerViewModel = searchConditionManagerViewModel;

		this.SortOrder = addressRepository.SortOrder
			.ToTwoWayBindableReactiveProperty(addressRepository.SortOrder.Value, this.CompositeDisposable)
			.AddTo(this.CompositeDisposable);
		this.SortOrderToolTip = this.SortOrder
			.Select(order => this._stringProvider.GetString("AddressRepository_SortButtonToolTipFormat", this.GetSortOrderDisplayName(order)))
			.ToBindableReactiveProperty(this._stringProvider.GetString("AddressRepository_SortButtonToolTipFormat", this.GetSortOrderDisplayName(this.SortOrder.Value)))
			.AddTo(this.CompositeDisposable);

		var rootObservable = addressRepository.RootAddress.AsObservable();
		if (SynchronizationContext.Current != null) {
			rootObservable = rootObservable.ObserveOnCurrentSynchronizationContext();
		}

		this.RootAddress = rootObservable
			.Select(static AddressObject? (x) => x)
			.ToBindableReactiveProperty(addressRepository.RootAddress.Value)
			.AddTo(this.CompositeDisposable);

		this.IsEmpty = this.RootAddress
			.Select(root => root is null || root.ChildAddresses.Count == 0)
			.ToBindableReactiveProperty(addressRepository.RootAddress.Value is not { ChildAddresses.Count: > 0 })
			.AddTo(this.CompositeDisposable);

		this.HasOnlyUnacquiredPositions = this.RootAddress
			.Select(IsOnlyUnacquired)
			.ToBindableReactiveProperty(IsOnlyUnacquired(addressRepository.RootAddress.Value))
			.AddTo(this.CompositeDisposable);

		this.SelectedAddress = new BindableReactiveProperty<AddressObject?>().AddTo(this.CompositeDisposable);
		this.SetRepositoryConditionCommand = new ReactiveCommand().AddTo(this.CompositeDisposable);
		this.SetRepositoryConditionCommand
			.Subscribe(_ => {
				if (this.SelectedAddress.Value is not { } address) {
					return;
				}
				this._addressRepository.SetAddressCondition(address);
			})
			.AddTo(this.CompositeDisposable);
	}

	/// <summary>
	/// ツリー表示の並び順を取得します。
	/// </summary>
	public BindableReactiveProperty<AddressRepositorySortOrder> SortOrder {
		get;
	}

	/// <summary>
	/// 並び順切り替えボタンのツールチップ文字列を取得します。
	/// </summary>
	public BindableReactiveProperty<string> SortOrderToolTip {
		get;
	}

	/// <summary>
	/// ルート住所ノードを取得します。
	/// </summary>
	public BindableReactiveProperty<AddressObject?> RootAddress {
		get;
	}

	/// <summary>
	/// 選択中の住所ノードを取得します。
	/// </summary>
	public BindableReactiveProperty<AddressObject?> SelectedAddress {
		get;
	}

	/// <summary>
	/// ツリーが空（位置情報付きファイルが存在しない）かどうかを取得します。
	/// </summary>
	public BindableReactiveProperty<bool> IsEmpty {
		get;
	}

	/// <summary>
	/// ルート直下のノードが「住所未取得」のみかどうかを取得します。
	/// </summary>
	public BindableReactiveProperty<bool> HasOnlyUnacquiredPositions {
		get;
	}

	/// <summary>
	/// 検索行が 2 行以上あるかどうかを取得します。
	/// </summary>
	public bool HasMultipleSearchRows {
		get {
			return this._searchConditionManagerViewModel?.HasMultipleRows == true;
		}
	}

	/// <summary>
	/// 選択された住所ノードを検索条件に設定するコマンドを取得します。
	/// </summary>
	public ReactiveCommand SetRepositoryConditionCommand {
		get;
	}

	/// <summary>
	/// 並び順の表示名を取得します。
	/// </summary>
	/// <param name="sortOrder">並び順。</param>
	/// <returns>表示用の並び順名。</returns>
	public string GetSortOrderDisplayName(AddressRepositorySortOrder sortOrder) {
		return sortOrder switch {
			AddressRepositorySortOrder.Count => this._stringProvider.GetString("AddressRepository_SortOrder_Count"),
			AddressRepositorySortOrder.Name => this._stringProvider.GetString("AddressRepository_SortOrder_Name"),
			_ => this._stringProvider.GetString("AddressRepository_SortOrder_NorthToSouth"),
		};
	}

	/// <summary>
	/// 複数行時に表示する適用先行の選択肢一覧を取得します。
	/// </summary>
	/// <returns>選択肢一覧。</returns>
	public IReadOnlyList<SearchConditionRowOption> GetSearchRowOptions() {
		return this._searchConditionManagerViewModel?.GetRowTargetOptions() ?? [];
	}

	/// <summary>
	/// 指定した住所ノードを、指定された適用先（省略時は 1 行目）の検索条件として設定します。
	/// </summary>
	/// <param name="address">対象の住所ノード。</param>
	/// <param name="target">適用先ターゲット。</param>
	public void ApplyAddressCondition(AddressObject address, SearchConditionRowTarget? target = null) {
		ArgumentNullException.ThrowIfNull(address);
		this._addressRepository.SetAddressCondition(address, target);
	}

	/// <summary>
	/// ルート直下に「住所未取得」ノードだけがあるかどうかを判定します。
	/// </summary>
	private static bool IsOnlyUnacquired(AddressObject? root) {
		return root is { ChildAddresses.Count: 1 } && root.ChildAddresses[0].IsYet;
	}
}