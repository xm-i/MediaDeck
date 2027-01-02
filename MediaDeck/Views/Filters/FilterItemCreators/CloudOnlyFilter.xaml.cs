using MediaDeck.ViewModels.Filters.FilterItemCreators;

namespace MediaDeck.Views.Filters.FilterItemCreators;

/// <summary>
/// クラウドのみのファイルのフィルター入力用コントロール。
/// </summary>
public partial class CloudOnlyFilter {
	/// <summary>
	/// <see cref="CloudOnlyFilter"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	public CloudOnlyFilter() {
		this.InitializeComponent();
	}
}

/// <summary>
/// <see cref="CloudOnlyFilter"/> の基底クラス。
/// </summary>
public class CloudOnlyFilterControlBase : UserControlBase<CloudOnlyFilterCreatorViewModel>;