using MediaDeck.Common.Utilities;
using MediaDeck.Composition.Interfaces;
using MediaDeck.Composition.Interfaces.Files;
using MediaDeck.Core.Models.Files.Filter.FilterItemObjects;

namespace MediaDeck.ViewModels.Filters.FilterItemCreators;

/// <summary>
/// ファイルサイズフィルター作成ViewModel
/// </summary>
public class FileSizeFilterCreatorViewModel : FilterCreatorViewModelBase {
	/// <summary>
	/// <see cref="FileSizeFilterCreatorViewModel"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="target">追加先のフィルター条件編集 ViewModel。</param>
	/// <param name="stringProvider">文字列リソースプロバイダー。</param>
	public FileSizeFilterCreatorViewModel(ReactiveProperty<FilteringConditionEditorViewModel?> target, IStringProvider stringProvider)
		: base(target, stringProvider, FilterCreatorKind.FileSize, "\uEDA2") {
		this.MinSizeText = new BindableReactiveProperty<string>(string.Empty).AddTo(this.CompositeDisposable);
		this.MaxSizeText = new BindableReactiveProperty<string>(string.Empty).AddTo(this.CompositeDisposable);

		this.ApplyPresetCommand = new ReactiveCommand<string>().AddTo(this.CompositeDisposable);
		this.ApplyPresetCommand.Subscribe(preset => {
			(this.MinSizeText.Value, this.MaxSizeText.Value) = preset switch {
				"Under1MB" => (string.Empty, "1MB"),
				"1MBTo10MB" => ("1MB", "10MB"),
				"10MBTo100MB" => ("10MB", "100MB"),
				"100MBTo1GB" => ("100MB", "1GB"),
				"1GBPlus" => ("1GB", string.Empty),
				_ => (string.Empty, string.Empty),
			};
		}).AddTo(this.CompositeDisposable);

		this.ObserveInputs(this.MinSizeText.AsUnitObservable(), this.MaxSizeText.AsUnitObservable());
	}

	/// <summary>
	/// 最小サイズの入力文字列を取得します。
	/// </summary>
	public BindableReactiveProperty<string> MinSizeText {
		get;
	}

	/// <summary>
	/// 最大サイズの入力文字列を取得します。
	/// </summary>
	public BindableReactiveProperty<string> MaxSizeText {
		get;
	}

	/// <summary>
	/// サイズの範囲のプリセットを適用するコマンドを取得します。プリセットにない値を渡すと、入力を消します。
	/// </summary>
	public ReactiveCommand<string> ApplyPresetCommand {
		get;
	}

	/// <inheritdoc />
	protected override IFilterItemObject? CreateFilter() {
		if (!TryParseOptionalSize(this.MinSizeText.Value, out var min) ||
			!TryParseOptionalSize(this.MaxSizeText.Value, out var max) ||
			(min ?? max) is null ||
			min > max) {
			return null;
		}
		return new FileSizeFilterItemObject { MinBytes = min, MaxBytes = max };
	}

	/// <summary>
	/// サイズの入力文字列をバイト数に変換します。
	/// </summary>
	/// <param name="text">入力文字列。</param>
	/// <param name="bytes">バイト数。未入力の場合は <see langword="null"/>。</param>
	/// <returns>未入力か、正しいサイズの場合は <see langword="true"/>。</returns>
	private static bool TryParseOptionalSize(string? text, out long? bytes) {
		bytes = null;
		if (string.IsNullOrWhiteSpace(text)) {
			return true;
		}
		if (!FileSizeText.TryParse(text, out var parsed)) {
			return false;
		}
		bytes = parsed;
		return true;
	}
}