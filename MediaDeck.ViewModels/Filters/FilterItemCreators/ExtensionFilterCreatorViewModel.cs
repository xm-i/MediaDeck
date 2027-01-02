using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces;
using MediaDeck.Composition.Interfaces.Files;
using MediaDeck.Core.Models.Files.Filter.FilterItemObjects;
using MediaDeck.Core.Primitives;

namespace MediaDeck.ViewModels.Filters.FilterItemCreators;

/// <summary>
/// 拡張子フィルター作成ViewModel
/// </summary>
public class ExtensionFilterCreatorViewModel : FilterCreatorViewModelBase {
	/// <summary>
	/// 拡張子の区切り。日本語入力のまま打った読点なども受け付ける。
	/// </summary>
	private static readonly char[] _separators = [',', ';', '/', '|', ' ', '\t', '\u3000', '、', '，', '､', '；'];

	/// <summary>
	/// <see cref="ExtensionFilterCreatorViewModel"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="target">追加先のフィルター条件編集 ViewModel。</param>
	/// <param name="stringProvider">文字列リソースプロバイダー。</param>
	public ExtensionFilterCreatorViewModel(ReactiveProperty<FilteringConditionEditorViewModel?> target, IStringProvider stringProvider)
		: base(target, stringProvider, FilterCreatorKind.Extension, "\uE8A5") {
		this.ExtensionsText = new BindableReactiveProperty<string>(string.Empty).AddTo(this.CompositeDisposable);
		this.SearchTypeList = this.CreateSearchTypeList();
		this.SearchType = new BindableReactiveProperty<DisplayObject<SearchTypeInclude>?>(this.SearchTypeList[0]).AddTo(this.CompositeDisposable);

		this.ObserveInputs(this.ExtensionsText.AsUnitObservable(), this.SearchType.AsUnitObservable());
	}

	/// <summary>
	/// 拡張子の入力文字列を取得します。区切って複数入力できます。
	/// </summary>
	public BindableReactiveProperty<string> ExtensionsText {
		get;
	}

	/// <summary>
	/// 入力した拡張子のファイルに絞り込むか、それ以外のファイルに絞り込むかの選択状態を取得します。
	/// </summary>
	public BindableReactiveProperty<DisplayObject<SearchTypeInclude>?> SearchType {
		get;
	}

	/// <summary>
	/// 含む/含まないの選択候補を取得します。
	/// </summary>
	public IReadOnlyList<DisplayObject<SearchTypeInclude>> SearchTypeList {
		get;
	}

	/// <inheritdoc />
	protected override IFilterItemObject? CreateFilter() {
		var extensions = ParseExtensions(this.ExtensionsText.Value);
		if (extensions.Count == 0 || this.SearchType.Value is not { } searchType) {
			return null;
		}
		var filter = new ExtensionFilterItemObject { SearchType = searchType.Value };
		filter.Extensions.AddRange(extensions);
		return filter;
	}

	/// <inheritdoc />
	protected override void OnFilterAdded() {
		this.ExtensionsText.Value = string.Empty;
	}

	/// <summary>
	/// 入力文字列を拡張子に分けます。「.jpg」「*.jpg」のように入力されたときは、先頭の記号を取り除きます。
	/// </summary>
	/// <param name="text">入力文字列。</param>
	/// <returns>重複を除いた拡張子（小文字）。</returns>
	private static IReadOnlyList<string> ParseExtensions(string? text) {
		return [
			.. (text ?? string.Empty)
				.Split(_separators, StringSplitOptions.RemoveEmptyEntries)
				.Select(x => x.TrimStart('*', '.').ToLowerInvariant())
				.Where(x => x.Length > 0)
				.Distinct(),
		];
	}
}