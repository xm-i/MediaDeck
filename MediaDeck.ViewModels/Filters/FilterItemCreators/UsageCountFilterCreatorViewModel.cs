using MediaDeck.Composition.Interfaces;
using MediaDeck.Composition.Interfaces.Files;
using MediaDeck.Core.Models.Files.Filter.FilterItemObjects;

namespace MediaDeck.ViewModels.Filters.FilterItemCreators;

/// <summary>
/// 使用回数フィルター作成ViewModel
/// </summary>
public class UsageCountFilterCreatorViewModel : FilterCreatorViewModelBase {
	/// <summary>
	/// <see cref="UsageCountFilterCreatorViewModel"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="target">追加先のフィルター条件編集 ViewModel。</param>
	/// <param name="stringProvider">文字列リソースプロバイダー。</param>
	public UsageCountFilterCreatorViewModel(ReactiveProperty<FilteringConditionEditorViewModel?> target, IStringProvider stringProvider)
		: base(target, stringProvider, FilterCreatorKind.UsageCount, "\uE9D2") {
		this.MinValue = new BindableReactiveProperty<double>(double.NaN).AddTo(this.CompositeDisposable);
		this.MaxValue = new BindableReactiveProperty<double>(double.NaN).AddTo(this.CompositeDisposable);

		this.ApplyPresetCommand = new ReactiveCommand<string>().AddTo(this.CompositeDisposable);
		this.ApplyPresetCommand.Subscribe(preset => {
			(this.MinValue.Value, this.MaxValue.Value) = preset switch {
				"Zero" => (double.NaN, 0),
				"1Plus" => (1, double.NaN),
				"10Plus" => (10, double.NaN),
				_ => (double.NaN, double.NaN),
			};
		}).AddTo(this.CompositeDisposable);

		this.ObserveInputs(this.MinValue.AsUnitObservable(), this.MaxValue.AsUnitObservable());
	}

	/// <summary>
	/// 最小の回数（未入力時は <see cref="double.NaN"/>）を取得します。
	/// </summary>
	public BindableReactiveProperty<double> MinValue {
		get;
	}

	/// <summary>
	/// 最大の回数（未入力時は <see cref="double.NaN"/>）を取得します。
	/// </summary>
	public BindableReactiveProperty<double> MaxValue {
		get;
	}

	/// <summary>
	/// 回数の範囲のプリセットを適用するコマンドを取得します。プリセットにない値を渡すと、入力を消します。
	/// </summary>
	public ReactiveCommand<string> ApplyPresetCommand {
		get;
	}

	/// <inheritdoc />
	protected override IFilterItemObject? CreateFilter() {
		if (!ResolutionFilterCreatorViewModel.TryParseDimension(this.MinValue.Value, out var min) ||
			!ResolutionFilterCreatorViewModel.TryParseDimension(this.MaxValue.Value, out var max) ||
			(min ?? max) is null ||
			min > max) {
			return null;
		}
		return new UsageCountFilterItemObject { Min = min, Max = max };
	}
}