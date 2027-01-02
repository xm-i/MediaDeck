using MediaDeck.ViewModels.Filters.FilterItemCreators;

namespace MediaDeck.Views.Filters.FilterItemCreators;

/// <summary>
/// 使用回数フィルター入力用コントロール。
/// </summary>
public partial class UsageCountFilter {
	/// <summary>
	/// <see cref="UsageCountFilter"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	public UsageCountFilter() {
		this.InitializeComponent();
	}
}

/// <summary>
/// <see cref="UsageCountFilter"/> の基底クラス。
/// </summary>
public class UsageCountFilterControlBase : UserControlBase<UsageCountFilterCreatorViewModel>;