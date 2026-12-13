using MediaDeck.Common.Base;
using MediaDeck.Common.Utilities;
using MediaDeck.Composition.Interfaces;
using MediaDeck.Core.Models.Files.Filter.FilterItemObjects;

namespace MediaDeck.ViewModels.Filters.FilterItemCreators;

/// <summary>
/// 再生時間フィルター作成ViewModel
/// </summary>
public class DurationFilterCreatorViewModel : ViewModelBase, IFilterCreatorViewModel {
	private readonly IStringProvider _stringProvider;

	/// <summary>
	/// <see cref="DurationFilterCreatorViewModel"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="target">追加先のフィルター条件編集 ViewModel。</param>
	/// <param name="stringProvider">文字列リソースプロバイダー。</param>
	public DurationFilterCreatorViewModel(ReactiveProperty<FilteringConditionEditorViewModel?> target, IStringProvider stringProvider) {
		this._stringProvider = stringProvider;
		this.IsSelected = new BindableReactiveProperty<bool>(false).AddTo(this.CompositeDisposable);
		this.MinDurationText = new BindableReactiveProperty<string>(string.Empty).AddTo(this.CompositeDisposable);
		this.MaxDurationText = new BindableReactiveProperty<string>(string.Empty).AddTo(this.CompositeDisposable);

		this.ApplyPresetCommand = new ReactiveCommand<string>().AddTo(this.CompositeDisposable);
		this.ApplyPresetCommand.Subscribe(preset => {
			switch (preset) {
				case "Under1m":
					this.MinDurationText.Value = string.Empty;
					this.MaxDurationText.Value = "1:00";
					break;
				case "1mTo10m":
					this.MinDurationText.Value = "1:00";
					this.MaxDurationText.Value = "10:00";
					break;
				case "10mTo30m":
					this.MinDurationText.Value = "10:00";
					this.MaxDurationText.Value = "30:00";
					break;
				case "30mTo1h":
					this.MinDurationText.Value = "30:00";
					this.MaxDurationText.Value = "1:00:00";
					break;
				case "1hPlus":
					this.MinDurationText.Value = "1:00:00";
					this.MaxDurationText.Value = string.Empty;
					break;
			}
		}).AddTo(this.CompositeDisposable);

		this.ClearDurationCommand = new ReactiveCommand().AddTo(this.CompositeDisposable);
		this.ClearDurationCommand.Subscribe(_ => {
			this.MinDurationText.Value = string.Empty;
			this.MaxDurationText.Value = string.Empty;
		}).AddTo(this.CompositeDisposable);

		this.AddFilterCommand = this.MinDurationText
			.CombineLatest(
				this.MaxDurationText,
				(minText, maxText) => TryParseRange(minText, maxText, out _, out _))
			.ToReactiveCommand()
			.AddTo(this.CompositeDisposable);

		this.AddFilterCommand.Subscribe(_ => {
			if (!TryParseRange(this.MinDurationText.Value, this.MaxDurationText.Value, out var min, out var max)) {
				return;
			}

			target.Value?.AddFilter(new DurationFilterItemObject {
				MinSeconds = min,
				MaxSeconds = max
			});
		}).AddTo(this.CompositeDisposable);
	}

	/// <inheritdoc />
	public FilterCreatorKind Kind {
		get {
			return FilterCreatorKind.Duration;
		}
	}

	/// <inheritdoc />
	public string Title {
		get {
			return this._stringProvider.GetString("FilterCreator_Duration_Title");
		}
	}

	/// <inheritdoc />
	public string ShortTitle {
		get {
			return this._stringProvider.GetString("FilterCreator_Duration_ShortTitle");
		}
	}

	/// <inheritdoc />
	public string IconGlyph {
		get {
			return "\uE916";
		}
	}

	/// <inheritdoc />
	public string Description {
		get {
			return this._stringProvider.GetString("FilterCreator_Duration_Description");
		}
	}

	/// <inheritdoc />
	public BindableReactiveProperty<bool> IsSelected {
		get;
	}

	/// <summary>
	/// 最小再生時間の入力文字列を取得します。
	/// </summary>
	public BindableReactiveProperty<string> MinDurationText {
		get;
	}

	/// <summary>
	/// 最大再生時間の入力文字列を取得します。
	/// </summary>
	public BindableReactiveProperty<string> MaxDurationText {
		get;
	}

	/// <summary>
	/// 再生時間範囲のプリセットを適用するコマンドを取得します。
	/// </summary>
	public ReactiveCommand<string> ApplyPresetCommand {
		get;
	}

	/// <summary>
	/// 最小・最大再生時間の入力をクリアするコマンドを取得します。
	/// </summary>
	public ReactiveCommand ClearDurationCommand {
		get;
	}

	/// <inheritdoc />
	public ReactiveCommand AddFilterCommand {
		get;
	}

	private static bool TryParseOptionalDuration(string? text, out double? seconds) {
		if (string.IsNullOrWhiteSpace(text)) {
			seconds = null;
			return true;
		}
		if (DurationText.TryParse(text, out var parsed)) {
			seconds = parsed;
			return true;
		}
		seconds = null;
		return false;
	}

	private static bool TryParseRange(string? minText, string? maxText, out double? minSeconds, out double? maxSeconds) {
		minSeconds = null;
		maxSeconds = null;
		if (!TryParseOptionalDuration(minText, out minSeconds) || !TryParseOptionalDuration(maxText, out maxSeconds)) {
			return false;
		}
		if (!minSeconds.HasValue && !maxSeconds.HasValue) {
			return false;
		}
		if (minSeconds.HasValue && maxSeconds.HasValue && minSeconds.Value > maxSeconds.Value) {
			return false;
		}
		return true;
	}
}