using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces;
using MediaDeck.Composition.Interfaces.Files;
using MediaDeck.Core.Models.Files.Filter.FilterItemObjects;
using MediaDeck.Core.Primitives;

namespace MediaDeck.ViewModels.Filters.FilterItemCreators;

/// <summary>
/// 日時フィルター作成ViewModel
/// </summary>
public class DateTimeFilterCreatorViewModel : FilterCreatorViewModelBase {
	/// <summary>
	/// 「過去 30 日以内」などで指定できる、今日からの長さの最大値。
	/// </summary>
	public const int MaxAmount = 9999;

	/// <summary>
	/// 「過去 30 日以内」などの、今日からの長さの初期値。
	/// </summary>
	private const int DefaultAmount = 30;

	/// <summary>
	/// <see cref="DateTimeFilterCreatorViewModel"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="target">追加先のフィルター条件編集 ViewModel。</param>
	/// <param name="stringProvider">文字列リソースプロバイダー。</param>
	public DateTimeFilterCreatorViewModel(ReactiveProperty<FilteringConditionEditorViewModel?> target, IStringProvider stringProvider)
		: base(target, stringProvider, FilterCreatorKind.DateTime, "\uE787") {
		this.TargetList = [
			.. new[] {
				DateTimeFilterTarget.TakenTime,
				DateTimeFilterTarget.CreationTime,
				DateTimeFilterTarget.ModifiedTime,
				DateTimeFilterTarget.RegisteredTime,
				DateTimeFilterTarget.LastViewedTime,
				DateTimeFilterTarget.LastAccessTime,
			}.Select(x => new DisplayObject<DateTimeFilterTarget>(stringProvider.GetString($"SearchProperty_{x}"), x)),
		];
		this.Target = new BindableReactiveProperty<DisplayObject<DateTimeFilterTarget>?>(this.TargetList[0]).AddTo(this.CompositeDisposable);

		IReadOnlyList<DisplayObject<DateTimeFilterMode>> periodModes = [
			this.CreateModeItem(DateTimeFilterMode.Within),
			this.CreateModeItem(DateTimeFilterMode.Before),
			this.CreateModeItem(DateTimeFilterMode.Range),
		];
		IReadOnlyList<DisplayObject<DateTimeFilterMode>> allModes = [
			.. periodModes,
			this.CreateModeItem(DateTimeFilterMode.HasValue),
			this.CreateModeItem(DateTimeFilterMode.HasNoValue),
		];
		this.ModeList = new BindableReactiveProperty<IReadOnlyList<DisplayObject<DateTimeFilterMode>>>(allModes).AddTo(this.CompositeDisposable);
		this.Mode = new BindableReactiveProperty<DisplayObject<DateTimeFilterMode>?>(allModes[0]).AddTo(this.CompositeDisposable);
		// 記録されていないことがある日時だけ、記録の有無で絞り込めるようにする
		this.Target
			.Select(x => x?.Value is DateTimeFilterTarget.TakenTime or DateTimeFilterTarget.LastViewedTime ? allModes : periodModes)
			.DistinctUntilChanged()
			.Skip(1)
			.Subscribe(modes => {
				var mode = this.Mode.Value;
				this.ModeList.Value = modes;
				// 一覧が置き換わると画面の選択は外れるため、選び直す
				this.Mode.Value = mode is not null && modes.Contains(mode) ? mode : modes[0];
			})
			.AddTo(this.CompositeDisposable);

		this.FromDate = new BindableReactiveProperty<DateTimeOffset?>(null).AddTo(this.CompositeDisposable);
		this.ToDate = new BindableReactiveProperty<DateTimeOffset?>(null).AddTo(this.CompositeDisposable);
		this.AmountValue = new BindableReactiveProperty<double>(DefaultAmount).AddTo(this.CompositeDisposable);
		this.UnitList = [
			new DisplayObject<DateTimeFilterUnit>(stringProvider.GetString("FilterCreator_DateTime_Unit_Day"), DateTimeFilterUnit.Day),
			new DisplayObject<DateTimeFilterUnit>(stringProvider.GetString("FilterCreator_DateTime_Unit_Week"), DateTimeFilterUnit.Week),
			new DisplayObject<DateTimeFilterUnit>(stringProvider.GetString("FilterCreator_DateTime_Unit_Month"), DateTimeFilterUnit.Month),
			new DisplayObject<DateTimeFilterUnit>(stringProvider.GetString("FilterCreator_DateTime_Unit_Year"), DateTimeFilterUnit.Year)
		];
		this.Unit = new BindableReactiveProperty<DisplayObject<DateTimeFilterUnit>?>(this.UnitList[0]).AddTo(this.CompositeDisposable);

		this.IsRangeMode = this.Mode
			.Select(x => x?.Value == DateTimeFilterMode.Range)
			.ToBindableReactiveProperty(false)
			.AddTo(this.CompositeDisposable);
		this.IsRelativeMode = this.Mode
			.Select(x => x?.Value is DateTimeFilterMode.Within or DateTimeFilterMode.Before)
			.ToBindableReactiveProperty(false)
			.AddTo(this.CompositeDisposable);

		this.ObserveInputs(
			this.Target.AsUnitObservable(),
			this.Mode.AsUnitObservable(),
			this.FromDate.AsUnitObservable(),
			this.ToDate.AsUnitObservable(),
			this.AmountValue.AsUnitObservable(),
			this.Unit.AsUnitObservable());
	}

	/// <summary>
	/// 比べる日時の選択状態を取得します。
	/// </summary>
	public BindableReactiveProperty<DisplayObject<DateTimeFilterTarget>?> Target {
		get;
	}

	/// <summary>
	/// 比べる日時の選択候補一覧を取得します。
	/// </summary>
	public IReadOnlyList<DisplayObject<DateTimeFilterTarget>> TargetList {
		get;
	}

	/// <summary>
	/// 絞り込み方の選択状態を取得します。
	/// </summary>
	public BindableReactiveProperty<DisplayObject<DateTimeFilterMode>?> Mode {
		get;
	}

	/// <summary>
	/// 絞り込み方の選択候補一覧を取得します。比べる日時によって変わります。
	/// </summary>
	public BindableReactiveProperty<IReadOnlyList<DisplayObject<DateTimeFilterMode>>> ModeList {
		get;
	}

	/// <summary>
	/// 期間で絞り込む種類が選ばれているかどうかを取得します。
	/// </summary>
	public BindableReactiveProperty<bool> IsRangeMode {
		get;
	}

	/// <summary>
	/// 今日からの長さで絞り込む種類が選ばれているかどうかを取得します。
	/// </summary>
	public BindableReactiveProperty<bool> IsRelativeMode {
		get;
	}

	/// <summary>
	/// 期間の最初の日を取得します。
	/// </summary>
	public BindableReactiveProperty<DateTimeOffset?> FromDate {
		get;
	}

	/// <summary>
	/// 期間の最後の日を取得します。
	/// </summary>
	public BindableReactiveProperty<DateTimeOffset?> ToDate {
		get;
	}

	/// <summary>
	/// 今日からの長さ（未入力時は <see cref="double.NaN"/>）を取得します。
	/// </summary>
	public BindableReactiveProperty<double> AmountValue {
		get;
	}

	/// <summary>
	/// 今日からの長さの単位の選択状態を取得します。
	/// </summary>
	public BindableReactiveProperty<DisplayObject<DateTimeFilterUnit>?> Unit {
		get;
	}

	/// <summary>
	/// 今日からの長さの単位の選択候補一覧を取得します。
	/// </summary>
	public IReadOnlyList<DisplayObject<DateTimeFilterUnit>> UnitList {
		get;
	}

	/// <inheritdoc />
	protected override IFilterItemObject? CreateFilter() {
		if (this.Target.Value is not { } target || this.Mode.Value is not { } mode) {
			return null;
		}
		var filter = new DateTimeFilterItemObject { Target = target.Value, Mode = mode.Value };
		switch (mode.Value) {
			case DateTimeFilterMode.Range:
				filter.From = ToDateOnly(this.FromDate.Value);
				filter.To = ToDateOnly(this.ToDate.Value);
				return (filter.From ?? filter.To) is null || filter.From > filter.To ? null : filter;
			case DateTimeFilterMode.Within or DateTimeFilterMode.Before:
				// 未入力（NaN）は、どちらの比較も偽になる
				if (!(this.AmountValue.Value >= 1 && this.AmountValue.Value <= MaxAmount) || this.Unit.Value is not { } unit) {
					return null;
				}
				filter.Amount = (int)Math.Round(this.AmountValue.Value);
				filter.Unit = unit.Value;
				return filter;
			default:
				return filter;
		}
	}

	/// <summary>
	/// 絞り込み方の選択候補を作成します。
	/// </summary>
	/// <param name="mode">絞り込み方。</param>
	/// <returns>選択候補。</returns>
	private DisplayObject<DateTimeFilterMode> CreateModeItem(DateTimeFilterMode mode) {
		return new(this.StringProvider.GetString($"FilterCreator_DateTime_Mode_{mode}"), mode);
	}

	/// <summary>
	/// カレンダーで選んだ日を日付に変換します。
	/// </summary>
	/// <param name="date">カレンダーで選んだ日。</param>
	/// <returns>日付。選ばれていない場合は <see langword="null"/>。</returns>
	private static DateOnly? ToDateOnly(DateTimeOffset? date) {
		return date is { } value ? DateOnly.FromDateTime(value.DateTime) : null;
	}
}