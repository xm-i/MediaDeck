using MediaDeck.Common.Base;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces;
using MediaDeck.Composition.Interfaces.Files;
using MediaDeck.Core.Models.Files.Filter.FilterItemObjects;
using MediaDeck.Core.Primitives;

namespace MediaDeck.ViewModels.Filters.FilterItemCreators;

/// <summary>
/// 存在フィルター作成ViewModel
/// </summary>
public class ExistsFilterCreatorViewModel : ViewModelBase, IFilterCreatorViewModel {
	private readonly IStringProvider _stringProvider;

	/// <summary>
	/// <see cref="ExistsFilterCreatorViewModel"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="target">追加先のフィルター条件編集 ViewModel。</param>
	/// <param name="stringProvider">文字列リソースプロバイダー。</param>
	public ExistsFilterCreatorViewModel(ReactiveProperty<FilteringConditionEditorViewModel?> target, IStringProvider stringProvider) {
		this._stringProvider = stringProvider;
		this.IsSelected = new BindableReactiveProperty<bool>(false).AddTo(this.CompositeDisposable);
		this.Exists = new BindableReactiveProperty<DisplayObject<bool>?>().AddTo(this.CompositeDisposable);

		this.ExistsList = [
			new DisplayObject<bool>(this._stringProvider.GetString("FilterCreator_Exists_True"), true),
			new DisplayObject<bool>(this._stringProvider.GetString("FilterCreator_Exists_False"), false)
		];
		this.Exists.Value = this.ExistsList.First();

		this.ModeList = [
			new DisplayObject<ExistsFilterMode>(this._stringProvider.GetString("FilterCreator_Exists_Mode_Existence"), ExistsFilterMode.Existence),
			new DisplayObject<ExistsFilterMode>(this._stringProvider.GetString("FilterCreator_Exists_Mode_HealthStatus"), ExistsFilterMode.HealthStatus)
		];
		this.Mode = new BindableReactiveProperty<DisplayObject<ExistsFilterMode>?>(this.ModeList[0]).AddTo(this.CompositeDisposable);
		this.HealthStatusList = [
			new DisplayObject<FileHealthStatus>(this._stringProvider.GetString("SearchEnum_FileHealthStatus_ReadError"), FileHealthStatus.ReadError),
			new DisplayObject<FileHealthStatus>(this._stringProvider.GetString("SearchEnum_FileHealthStatus_NotRead"), FileHealthStatus.NotRead),
			new DisplayObject<FileHealthStatus>(this._stringProvider.GetString("SearchEnum_FileHealthStatus_Normal"), FileHealthStatus.Normal)
		];
		this.HealthStatus = new BindableReactiveProperty<DisplayObject<FileHealthStatus>?>(this.HealthStatusList[0]).AddTo(this.CompositeDisposable);

		this.IsExistenceMode = this.Mode
			.Select(x => x?.Value == ExistsFilterMode.Existence)
			.ToBindableReactiveProperty(false)
			.AddTo(this.CompositeDisposable);
		this.IsHealthStatusMode = this.Mode
			.Select(x => x?.Value == ExistsFilterMode.HealthStatus)
			.ToBindableReactiveProperty(false)
			.AddTo(this.CompositeDisposable);

		this.AddFilterCommand = this.Mode
			.CombineLatest(this.Exists, this.HealthStatus, (_, _, _) => this.CreateFilter() is not null)
			.ToReactiveCommand()
			.AddTo(this.CompositeDisposable);
		this.AddFilterCommand.Subscribe(_ => {
			if (this.CreateFilter() is { } filter) {
				target.Value?.AddFilter(filter);
			}
		}).AddTo(this.CompositeDisposable);
	}

	/// <inheritdoc />
	public FilterCreatorKind Kind {
		get {
			return FilterCreatorKind.Exists;
		}
	}

	/// <inheritdoc />
	public string Title {
		get {
			return this._stringProvider.GetString("FilterCreator_Exists_Title");
		}
	}

	/// <inheritdoc />
	public string ShortTitle {
		get {
			return this._stringProvider.GetString("FilterCreator_Exists_ShortTitle");
		}
	}

	/// <inheritdoc />
	public string IconGlyph {
		get {
			return "\uE9D5";
		}
	}

	/// <inheritdoc />
	public string Description {
		get {
			return this._stringProvider.GetString("FilterCreator_Exists_Description");
		}
	}

	/// <inheritdoc />
	public BindableReactiveProperty<bool> IsSelected {
		get;
	}

	/// <summary>
	/// 絞り込みの種類（ファイルの有無・読み込み状態）の選択状態を取得します。
	/// </summary>
	public BindableReactiveProperty<DisplayObject<ExistsFilterMode>?> Mode {
		get;
	}

	/// <summary>
	/// 絞り込みの種類の選択候補一覧を取得します。
	/// </summary>
	public IReadOnlyList<DisplayObject<ExistsFilterMode>> ModeList {
		get;
	}

	/// <summary>
	/// ファイルの有無で絞り込む種類が選ばれているかどうかを取得します。
	/// </summary>
	public BindableReactiveProperty<bool> IsExistenceMode {
		get;
	}

	/// <summary>
	/// 読み込み状態で絞り込む種類が選ばれているかどうかを取得します。
	/// </summary>
	public BindableReactiveProperty<bool> IsHealthStatusMode {
		get;
	}

	/// <summary>
	/// 読み込み状態の選択状態を取得します。
	/// </summary>
	public BindableReactiveProperty<DisplayObject<FileHealthStatus>?> HealthStatus {
		get;
	}

	/// <summary>
	/// 読み込み状態の選択候補一覧を取得します。
	/// </summary>
	public IReadOnlyList<DisplayObject<FileHealthStatus>> HealthStatusList {
		get;
	}

	/// <summary>
	/// ファイルが存在するか否かの選択状態を取得します。
	/// </summary>
	public BindableReactiveProperty<DisplayObject<bool>?> Exists {
		get;
	}

	/// <summary>
	/// ファイルが存在するか否かの選択候補一覧を取得します。
	/// </summary>
	public IReadOnlyList<DisplayObject<bool>> ExistsList {
		get;
	}

	/// <inheritdoc />
	public ReactiveCommand AddFilterCommand {
		get;
	}

	/// <summary>
	/// 現在の入力から、追加するフィルター項目を作成します。
	/// </summary>
	/// <returns>フィルター項目。選ばれていない場合は <see langword="null"/>。</returns>
	private IFilterItemObject? CreateFilter() {
		return this.Mode.Value?.Value switch {
			ExistsFilterMode.Existence when this.Exists.Value is { } exists => new ExistsFilterItemObject { Exists = exists.Value },
			ExistsFilterMode.HealthStatus when this.HealthStatus.Value is { } status => new HealthStatusFilterItemObject { Status = status.Value },
			_ => null,
		};
	}
}