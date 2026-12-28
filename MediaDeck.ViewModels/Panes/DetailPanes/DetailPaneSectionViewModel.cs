using MediaDeck.Common.Base;
using MediaDeck.Core.Models.DisplayItems;
using MediaDeck.Core.Primitives;

namespace MediaDeck.ViewModels.Panes.DetailPanes;

/// <summary>
/// 詳細ペインで、続けて並ぶ同じ見た目の項目のまとまりの ViewModel。
/// </summary>
public class DetailPaneSectionViewModel : ViewModelBase {
	/// <summary>
	/// <see cref="DetailPaneSectionViewModel"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="section">まとまりの内容</param>
	/// <param name="properties">選択中のファイルのプロパティ一覧</param>
	/// <param name="keepsPropertyOrder">プロパティを、設定した順ではなく一覧の順で並べるかどうか</param>
	public DetailPaneSectionViewModel(DetailPaneSection section, Observable<FileProperty[]> properties, bool keepsPropertyOrder) {
		this.Kind = section.Kind;
		this.Items = section.Items;
		this.Properties = (section.Kind == DetailPaneSectionKind.Properties
				? properties.Select(x => SelectProperties(x, section.Items, keepsPropertyOrder))
				: Observable.Empty<FileProperty[]>())
			.ToBindableReactiveProperty([])
			.AddTo(this.CompositeDisposable);
	}

	/// <summary>
	/// まとまりの種類
	/// </summary>
	public DetailPaneSectionKind Kind {
		get;
	}

	/// <summary>
	/// まとまりに含まれる項目の ID（上から表示する順）
	/// </summary>
	public IReadOnlyList<string> Items {
		get;
	}

	/// <summary>
	/// 表示するプロパティ（値のない項目を除いたもの。プロパティ以外のまとまりでは空）
	/// </summary>
	public BindableReactiveProperty<FileProperty[]> Properties {
		get;
	}

	/// <summary>
	/// プロパティ一覧から、まとまりに含まれる項目を取り出します。
	/// </summary>
	/// <param name="properties">プロパティ一覧</param>
	/// <param name="itemIds">まとまりに含まれる項目の ID</param>
	/// <param name="keepsPropertyOrder">一覧の順で並べるかどうか</param>
	/// <returns>表示するプロパティ</returns>
	private static FileProperty[] SelectProperties(FileProperty[] properties, IReadOnlyList<string> itemIds, bool keepsPropertyOrder) {
		return keepsPropertyOrder
			? [.. properties.Where(x => itemIds.Contains(x.Id))]
			: [.. itemIds.SelectMany(x => properties.Where(y => y.Id == x))];
	}
}