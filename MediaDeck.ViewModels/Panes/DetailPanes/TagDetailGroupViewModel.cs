using MediaDeck.Common.Base;
using MediaDeck.Composition.Interfaces;
using MediaDeck.Composition.Interfaces.Tags;

namespace MediaDeck.ViewModels.Panes.DetailPanes;

/// <summary>
/// タグ詳細ペインでカテゴリごとにタグをまとめるグループ ViewModel。
/// </summary>
public class TagDetailGroupViewModel : ViewModelBase {
	/// <summary>
	/// <see cref="TagDetailGroupViewModel"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="category">対象のタグカテゴリモデル（未設定の場合は null）</param>
	/// <param name="items">このグループに属するタグチップ ViewModel 一覧</param>
	/// <param name="stringProvider">文字列リソースプロバイダー</param>
	public TagDetailGroupViewModel(
		ITagCategoryModel? category,
		IReadOnlyList<TagDetailItemViewModel> items,
		IStringProvider stringProvider) {
		this.CategoryId = category?.TagCategoryId;
		this.ColorIndex = ResolveColorIndex(this.CategoryId);
		this.Items = items;

		foreach (var item in items) {
			item.AddTo(this.CompositeDisposable);
		}

		var initialName = ResolveCategoryName(category, stringProvider);
		this.CategoryName = new BindableReactiveProperty<string>(initialName).AddTo(this.CompositeDisposable);

		if (category?.Changed is { } changed) {
			changed
				.Subscribe(_ => {
					var updatedName = ResolveCategoryName(category, stringProvider);
					this.CategoryName.Value = updatedName;
					foreach (var item in this.Items) {
						item.CategoryName.Value = updatedName;
					}
				})
				.AddTo(this.CompositeDisposable);
		}
	}

	/// <summary>
	/// カテゴリ ID を取得します（未設定の場合は null）。
	/// </summary>
	public int? CategoryId {
		get;
	}

	/// <summary>
	/// カテゴリ名を取得します。
	/// </summary>
	public BindableReactiveProperty<string> CategoryName {
		get;
	}

	/// <summary>
	/// カテゴリに対応するカラーインデックス (0〜6) を取得します。
	/// </summary>
	public int ColorIndex {
		get;
	}

	/// <summary>
	/// このグループ内のタグ件数を取得します。
	/// </summary>
	public int TagCount {
		get {
			return this.Items.Count;
		}
	}

	/// <summary>
	/// このグループに属するタグチップ ViewModel 一覧を取得します。
	/// </summary>
	public IReadOnlyList<TagDetailItemViewModel> Items {
		get;
	}

	/// <summary>
	/// カテゴリ ID から安定したカラーインデックス (0 = 未設定, 1〜6 = カテゴリカラー) を決定します。
	/// </summary>
	/// <param name="categoryId">カテゴリ ID（未設定時は null）</param>
	/// <returns>0〜6 のカラーインデックス</returns>
	public static int ResolveColorIndex(int? categoryId) {
		if (categoryId is null) {
			return 0;
		}

		return ((((categoryId.Value - 1) % 6) + 6) % 6) + 1;
	}

	/// <summary>
	/// カテゴリモデルから表示用カテゴリ名を解決します。
	/// </summary>
	/// <param name="category">カテゴリモデル</param>
	/// <param name="stringProvider">文字列リソースプロバイダー</param>
	/// <returns>表示用カテゴリ名</returns>
	public static string ResolveCategoryName(ITagCategoryModel? category, IStringProvider stringProvider) {
		return !string.IsNullOrWhiteSpace(category?.TagCategoryName)
			? category.TagCategoryName
			: stringProvider.GetString("TagCategory_Unassigned_Name");
	}
}