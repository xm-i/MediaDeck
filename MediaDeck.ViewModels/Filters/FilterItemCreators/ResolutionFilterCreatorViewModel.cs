using MediaDeck.Common.Base;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces;
using MediaDeck.Composition.Interfaces.Files;
using MediaDeck.Composition.Objects;
using MediaDeck.Core.Models.Files.Filter.FilterItemObjects;
using MediaDeck.Core.Primitives;

namespace MediaDeck.ViewModels.Filters.FilterItemCreators;

/// <summary>
/// 解像度フィルター作成ViewModel
/// </summary>
public class ResolutionFilterCreatorViewModel : ViewModelBase, IFilterCreatorViewModel {
	private readonly IStringProvider _stringProvider;

	/// <summary>
	/// <see cref="ResolutionFilterCreatorViewModel"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="target">追加先のフィルター条件編集 ViewModel。</param>
	/// <param name="stringProvider">文字列リソースプロバイダー。</param>
	public ResolutionFilterCreatorViewModel(ReactiveProperty<FilteringConditionEditorViewModel?> target, IStringProvider stringProvider) {
		this._stringProvider = stringProvider;
		this.IsOperatorFirst = stringProvider.IsFilterOperatorFirst();
		this.IsSelected = new BindableReactiveProperty<bool>(false).AddTo(this.CompositeDisposable);
		this.WidthValue = new BindableReactiveProperty<double>(double.NaN).AddTo(this.CompositeDisposable);
		this.HeightValue = new BindableReactiveProperty<double>(double.NaN).AddTo(this.CompositeDisposable);
		this.SearchType = new BindableReactiveProperty<DisplayObject<SearchTypeComparison>?>().AddTo(this.CompositeDisposable);

		this.SearchTypeList = [
			new DisplayObject<SearchTypeComparison>(this._stringProvider.GetString("FilterCreator_Comparison_GreaterThan"), SearchTypeComparison.GreaterThan),
			new DisplayObject<SearchTypeComparison>(this._stringProvider.GetString("FilterCreator_Comparison_GreaterThanOrEqual"), SearchTypeComparison.GreaterThanOrEqual),
			new DisplayObject<SearchTypeComparison>(this._stringProvider.GetString("FilterCreator_Comparison_Equal"), SearchTypeComparison.Equal),
			new DisplayObject<SearchTypeComparison>(this._stringProvider.GetString("FilterCreator_Comparison_LessThanOrEqual"), SearchTypeComparison.LessThanOrEqual),
			new DisplayObject<SearchTypeComparison>(this._stringProvider.GetString("FilterCreator_Comparison_LessThan"), SearchTypeComparison.LessThan)
		];
		this.SearchType.Value = this.SearchTypeList.First(x => x.Value == SearchTypeComparison.GreaterThanOrEqual);

		this.ApplyPresetCommand = new ReactiveCommand<string>().AddTo(this.CompositeDisposable);
		this.ApplyPresetCommand.Subscribe(preset => {
			switch (preset) {
				case "HD":
					this.WidthValue.Value = 1280;
					this.HeightValue.Value = 720;
					break;
				case "FHD":
					this.WidthValue.Value = 1920;
					this.HeightValue.Value = 1080;
					break;
				case "4K":
					this.WidthValue.Value = 3840;
					this.HeightValue.Value = 2160;
					break;
			}
		}).AddTo(this.CompositeDisposable);

		this.ClearResolutionCommand = new ReactiveCommand().AddTo(this.CompositeDisposable);
		this.ClearResolutionCommand.Subscribe(_ => {
			this.WidthValue.Value = double.NaN;
			this.HeightValue.Value = double.NaN;
		}).AddTo(this.CompositeDisposable);

		this.ModeList = [
			new DisplayObject<ResolutionFilterMode>(this._stringProvider.GetString("FilterCreator_Resolution_Mode_Size"), ResolutionFilterMode.Size),
			new DisplayObject<ResolutionFilterMode>(this._stringProvider.GetString("FilterCreator_Resolution_Mode_Orientation"), ResolutionFilterMode.Orientation)
		];
		this.Mode = new BindableReactiveProperty<DisplayObject<ResolutionFilterMode>?>(this.ModeList[0]).AddTo(this.CompositeDisposable);
		this.OrientationList = [
			new DisplayObject<MediaOrientation>(this._stringProvider.GetString("FilterItem_Orientation_Landscape"), MediaOrientation.Landscape),
			new DisplayObject<MediaOrientation>(this._stringProvider.GetString("FilterItem_Orientation_Portrait"), MediaOrientation.Portrait),
			new DisplayObject<MediaOrientation>(this._stringProvider.GetString("FilterItem_Orientation_Square"), MediaOrientation.Square)
		];
		this.Orientation = new BindableReactiveProperty<DisplayObject<MediaOrientation>?>(this.OrientationList[0]).AddTo(this.CompositeDisposable);

		this.IsSizeMode = this.Mode
			.Select(x => x?.Value == ResolutionFilterMode.Size)
			.ToBindableReactiveProperty(false)
			.AddTo(this.CompositeDisposable);
		this.IsOrientationMode = this.Mode
			.Select(x => x?.Value == ResolutionFilterMode.Orientation)
			.ToBindableReactiveProperty(false)
			.AddTo(this.CompositeDisposable);

		this.AddFilterCommand = this.Mode
			.CombineLatest(
				this.WidthValue,
				this.HeightValue,
				this.SearchType,
				this.Orientation,
				(_, _, _, _, _) => this.CreateFilter() is not null)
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
			return FilterCreatorKind.Resolution;
		}
	}

	/// <inheritdoc />
	public string Title {
		get {
			return this._stringProvider.GetString("FilterCreator_Resolution_Title");
		}
	}

	/// <inheritdoc />
	public string ShortTitle {
		get {
			return this._stringProvider.GetString("FilterCreator_Resolution_ShortTitle");
		}
	}

	/// <inheritdoc />
	public string IconGlyph {
		get {
			return "\uE740";
		}
	}

	/// <inheritdoc />
	public string Description {
		get {
			return this._stringProvider.GetString("FilterCreator_Resolution_Description");
		}
	}

	/// <summary>
	/// 比較（以上・以下など）を値より前に置くかどうかを取得します。表示言語の語順で決まります。
	/// </summary>
	public bool IsOperatorFirst {
		get;
	}

	/// <inheritdoc />
	public BindableReactiveProperty<bool> IsSelected {
		get;
	}

	/// <summary>
	/// 絞り込みの種類（幅と高さ・向き）の選択状態を取得します。
	/// </summary>
	public BindableReactiveProperty<DisplayObject<ResolutionFilterMode>?> Mode {
		get;
	}

	/// <summary>
	/// 絞り込みの種類の選択候補一覧を取得します。
	/// </summary>
	public IReadOnlyList<DisplayObject<ResolutionFilterMode>> ModeList {
		get;
	}

	/// <summary>
	/// 幅と高さで絞り込む種類が選ばれているかどうかを取得します。
	/// </summary>
	public BindableReactiveProperty<bool> IsSizeMode {
		get;
	}

	/// <summary>
	/// 向きで絞り込む種類が選ばれているかどうかを取得します。
	/// </summary>
	public BindableReactiveProperty<bool> IsOrientationMode {
		get;
	}

	/// <summary>
	/// 向き（横長・縦長・正方形）の選択状態を取得します。
	/// </summary>
	public BindableReactiveProperty<DisplayObject<MediaOrientation>?> Orientation {
		get;
	}

	/// <summary>
	/// 向きの選択候補一覧を取得します。
	/// </summary>
	public IReadOnlyList<DisplayObject<MediaOrientation>> OrientationList {
		get;
	}

	/// <summary>
	/// 解像度の幅（未指定時は <see cref="double.NaN"/>）を取得します。
	/// </summary>
	public BindableReactiveProperty<double> WidthValue {
		get;
	}

	/// <summary>
	/// 解像度の高さ（未指定時は <see cref="double.NaN"/>）を取得します。
	/// </summary>
	public BindableReactiveProperty<double> HeightValue {
		get;
	}

	/// <summary>
	/// 比較方法を取得します。
	/// </summary>
	public BindableReactiveProperty<DisplayObject<SearchTypeComparison>?> SearchType {
		get;
	}

	/// <summary>
	/// 比較方法の選択候補一覧を取得します。
	/// </summary>
	public IReadOnlyList<DisplayObject<SearchTypeComparison>> SearchTypeList {
		get;
	}

	/// <summary>
	/// 解像度プリセットを適用するコマンドを取得します。
	/// </summary>
	public ReactiveCommand<string> ApplyPresetCommand {
		get;
	}

	/// <summary>
	/// 幅・高さの入力をクリアするコマンドを取得します。
	/// </summary>
	public ReactiveCommand ClearResolutionCommand {
		get;
	}

	/// <inheritdoc />
	public ReactiveCommand AddFilterCommand {
		get;
	}

	/// <summary>
	/// 現在の入力から、追加するフィルター項目を作成します。
	/// </summary>
	/// <returns>フィルター項目。入力が足りない場合や正しくない場合は <see langword="null"/>。</returns>
	private IFilterItemObject? CreateFilter() {
		if (this.Mode.Value?.Value == ResolutionFilterMode.Orientation) {
			return this.Orientation.Value is { } orientation ? new OrientationFilterItemObject { Orientation = orientation.Value } : null;
		}
		if (!TryParseDimension(this.WidthValue.Value, out var width) ||
			!TryParseDimension(this.HeightValue.Value, out var height) ||
			(!width.HasValue && !height.HasValue) ||
			this.SearchType.Value is not { } searchType) {
			return null;
		}
		if (width is { } w && height is { } h) {
			return new ResolutionFilterItemObject {
				Resolution = new ComparableSize(w, h),
				SearchType = searchType.Value
			};
		}
		return new ResolutionFilterItemObject {
			Width = width,
			Height = height,
			SearchType = searchType.Value
		};
	}

	/// <summary>
	/// NumberBox の値（<see cref="double"/>）を解像度の整数値（未指定時は <see langword="null"/>）へ検証付きで変換します。
	/// </summary>
	/// <param name="value">変換対象の値。</param>
	/// <param name="parsed">変換後の整数値。</param>
	/// <returns>有効な入力（未指定または範囲内の整数変換可能値）である場合は <see langword="true"/>。</returns>
	public static bool TryParseDimension(double value, out int? parsed) {
		if (double.IsNaN(value)) {
			parsed = null;
			return true;
		}
		if (double.IsInfinity(value) || value < 0 || value > int.MaxValue) {
			parsed = null;
			return false;
		}
		var rounded = Math.Round(value);
		if (rounded > int.MaxValue) {
			parsed = null;
			return false;
		}
		parsed = (int)rounded;
		return true;
	}
}