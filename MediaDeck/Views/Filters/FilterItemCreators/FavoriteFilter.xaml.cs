using MediaDeck.ViewModels.Filters.FilterItemCreators;

namespace MediaDeck.Views.Filters.FilterItemCreators;

/// <summary>
/// お気に入りフィルター入力用コントロール。
/// </summary>
public partial class FavoriteFilter {
	/// <summary>
	/// <see cref="FavoriteFilter"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	public FavoriteFilter() {
		this.InitializeComponent();
	}
}

/// <summary>
/// <see cref="FavoriteFilter"/> の基底クラス。
/// </summary>
public class FavoriteFilterControlBase : UserControlBase<FavoriteFilterCreatorViewModel>;