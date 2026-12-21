using System.Diagnostics.CodeAnalysis;
using MediaDeck.Common.Base;
using MediaDeck.Common.Utilities;
using MediaDeck.Composition.Interfaces;
using MediaDeck.Core.Models.Files.Filter.FilterItemObjects;
using MediaDeck.Core.Primitives;

namespace MediaDeck.ViewModels.Filters.FilterItemCreators;

/// <summary>
/// 座標フィルター作成ViewModel
/// </summary>
/// <remarks>
/// 位置情報の有無、または緯度・経度の範囲で絞り込むフィルターを作成する。
/// 地名で絞り込む条件（<see cref="LocationFilterItemObject.Text"/>）は、地名を取得・保存する機能がまだないため作成できないようにしている。
/// </remarks>
public class LocationFilterCreatorViewModel : ViewModelBase, IFilterCreatorViewModel {
	private readonly IStringProvider _stringProvider;

	/// <summary>
	/// <see cref="LocationFilterCreatorViewModel"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="target">追加先のフィルター条件編集 ViewModel。</param>
	/// <param name="stringProvider">文字列リソースプロバイダー。</param>
	public LocationFilterCreatorViewModel(ReactiveProperty<FilteringConditionEditorViewModel?> target, IStringProvider stringProvider) {
		this._stringProvider = stringProvider;
		this.IsSelected = new BindableReactiveProperty<bool>(false).AddTo(this.CompositeDisposable);

		this.ModeList = [
			new DisplayObject<LocationFilterMode>(this._stringProvider.GetString("FilterCreator_Location_Mode_Contains"), LocationFilterMode.Contains),
			new DisplayObject<LocationFilterMode>(this._stringProvider.GetString("FilterCreator_Location_Mode_Range"), LocationFilterMode.Range)
		];
		this.Mode = new BindableReactiveProperty<DisplayObject<LocationFilterMode>?>(this.ModeList[0]).AddTo(this.CompositeDisposable);

		this.HasLocation = new BindableReactiveProperty<DisplayObject<bool>?>().AddTo(this.CompositeDisposable);
		this.HasLocationList = [
			new DisplayObject<bool>(this._stringProvider.GetString("FilterCreator_Location_Contains_True"), true),
			new DisplayObject<bool>(this._stringProvider.GetString("FilterCreator_Location_Contains_False"), false)
		];
		this.HasLocation.Value = this.HasLocationList.First();

		this.SouthText = new BindableReactiveProperty<string>(string.Empty).AddTo(this.CompositeDisposable);
		this.NorthText = new BindableReactiveProperty<string>(string.Empty).AddTo(this.CompositeDisposable);
		this.WestText = new BindableReactiveProperty<string>(string.Empty).AddTo(this.CompositeDisposable);
		this.EastText = new BindableReactiveProperty<string>(string.Empty).AddTo(this.CompositeDisposable);

		this.IsContainsMode = this.Mode
			.Select(x => x?.Value == LocationFilterMode.Contains)
			.ToBindableReactiveProperty(false)
			.AddTo(this.CompositeDisposable);
		this.IsRangeMode = this.Mode
			.Select(x => x?.Value == LocationFilterMode.Range)
			.ToBindableReactiveProperty(false)
			.AddTo(this.CompositeDisposable);
		this.CrossesAntimeridian = this.WestText
			.CombineLatest(this.EastText, IsCrossingAntimeridian)
			.ToBindableReactiveProperty(false)
			.AddTo(this.CompositeDisposable);

		this.AddFilterCommand = Observable.Merge(
				this.Mode.Select(_ => Unit.Default),
				this.HasLocation.Select(_ => Unit.Default),
				this.SouthText.Select(_ => Unit.Default),
				this.NorthText.Select(_ => Unit.Default),
				this.WestText.Select(_ => Unit.Default),
				this.EastText.Select(_ => Unit.Default))
			.Select(_ => this.CanCreateFilter())
			.ToReactiveCommand()
			.AddTo(this.CompositeDisposable);
		this.AddFilterCommand.Subscribe(_ => {
			if (!this.TryCreateFilter(out var filter)) {
				return;
			}
			target.Value?.AddFilter(filter);
		}).AddTo(this.CompositeDisposable);
	}

	/// <inheritdoc />
	public FilterCreatorKind Kind {
		get {
			return FilterCreatorKind.Location;
		}
	}

	/// <inheritdoc />
	public string Title {
		get {
			return this._stringProvider.GetString("FilterCreator_Location_Title");
		}
	}

	/// <inheritdoc />
	public string ShortTitle {
		get {
			return this._stringProvider.GetString("FilterCreator_Location_ShortTitle");
		}
	}

	/// <inheritdoc />
	public string IconGlyph {
		get {
			return "\uE707";
		}
	}

	/// <inheritdoc />
	public string Description {
		get {
			return this._stringProvider.GetString("FilterCreator_Location_Description");
		}
	}

	/// <inheritdoc />
	public BindableReactiveProperty<bool> IsSelected {
		get;
	}

	/// <inheritdoc />
	public ReactiveCommand AddFilterCommand {
		get;
	}

	/// <summary>
	/// 絞り込みの種類（位置情報の有無・座標範囲）の選択状態を取得します。
	/// </summary>
	public BindableReactiveProperty<DisplayObject<LocationFilterMode>?> Mode {
		get;
	}

	/// <summary>
	/// 絞り込みの種類の選択候補一覧を取得します。
	/// </summary>
	public IReadOnlyList<DisplayObject<LocationFilterMode>> ModeList {
		get;
	}

	/// <summary>
	/// 位置情報の有無で絞り込む種類が選ばれているかどうかを取得します。
	/// </summary>
	public BindableReactiveProperty<bool> IsContainsMode {
		get;
	}

	/// <summary>
	/// 座標範囲で絞り込む種類が選ばれているかどうかを取得します。
	/// </summary>
	public BindableReactiveProperty<bool> IsRangeMode {
		get;
	}

	/// <summary>
	/// 座標情報を持っているか否かの選択状態を取得します。
	/// </summary>
	public BindableReactiveProperty<DisplayObject<bool>?> HasLocation {
		get;
	}

	/// <summary>
	/// 座標情報を持っているか否かの選択候補一覧を取得します。
	/// </summary>
	public IReadOnlyList<DisplayObject<bool>> HasLocationList {
		get;
	}

	/// <summary>
	/// 座標範囲の南端の緯度の入力文字列を取得します。
	/// </summary>
	public BindableReactiveProperty<string> SouthText {
		get;
	}

	/// <summary>
	/// 座標範囲の北端の緯度の入力文字列を取得します。
	/// </summary>
	public BindableReactiveProperty<string> NorthText {
		get;
	}

	/// <summary>
	/// 座標範囲の西端の経度の入力文字列を取得します。
	/// </summary>
	public BindableReactiveProperty<string> WestText {
		get;
	}

	/// <summary>
	/// 座標範囲の東端の経度の入力文字列を取得します。
	/// </summary>
	public BindableReactiveProperty<string> EastText {
		get;
	}

	/// <summary>
	/// 入力中の経度の範囲が、経度 180 度の線をまたぐ（西端が東端より大きい）かどうかを取得します。
	/// </summary>
	public BindableReactiveProperty<bool> CrossesAntimeridian {
		get;
	}

	/// <summary>
	/// 現在の入力からフィルターアイテムオブジェクトを作成できるかどうかを判定します。
	/// </summary>
	/// <returns>作成できる場合は <see langword="true"/>。</returns>
	private bool CanCreateFilter() {
		return this.TryCreateFilter(out _);
	}

	/// <summary>
	/// 現在の入力から追加するフィルターアイテムオブジェクトを作成します。
	/// </summary>
	/// <param name="filter">作成したフィルターアイテムオブジェクト。</param>
	/// <returns>入力が正しく、作成できた場合は <see langword="true"/>。</returns>
	private bool TryCreateFilter([NotNullWhen(true)] out LocationFilterItemObject? filter) {
		filter = null;
		switch (this.Mode.Value?.Value) {
			case LocationFilterMode.Contains:
				if (this.HasLocation.Value is not { } hasLocation) {
					return false;
				}
				filter = new LocationFilterItemObject { Contains = hasLocation.Value };
				return true;
			case LocationFilterMode.Range:
				if (!CoordinateText.TryParseLatitude(this.SouthText.Value, out var south) ||
					!CoordinateText.TryParseLatitude(this.NorthText.Value, out var north) ||
					!CoordinateText.TryParseLongitude(this.WestText.Value, out var west) ||
					!CoordinateText.TryParseLongitude(this.EastText.Value, out var east) ||
					south > north) {
					return false;
				}
				filter = new LocationFilterItemObject { South = south, North = north, West = west, East = east };
				return true;
			default:
				return false;
		}
	}

	/// <summary>
	/// 西端・東端の経度の入力が、経度 180 度の線をまたぐ範囲（西端が東端より大きい）になっているかを判定します。
	/// </summary>
	/// <param name="westText">西端の経度の入力文字列。</param>
	/// <param name="eastText">東端の経度の入力文字列。</param>
	/// <returns>どちらも正しい経度で、西端が東端より大きい場合は <see langword="true"/>。</returns>
	private static bool IsCrossingAntimeridian(string westText, string eastText) {
		return CoordinateText.TryParseLongitude(westText, out var west) &&
			CoordinateText.TryParseLongitude(eastText, out var east) &&
			west > east;
	}
}