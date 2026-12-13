using MediaDeck.ViewModels.Filters.FilterItemCreators;

namespace MediaDeck.Views.Filters.FilterItemCreators;

/// <summary>
/// 再生時間フィルター入力用コントロール。
/// </summary>
public partial class DurationFilter {
	/// <summary>
	/// <see cref="DurationFilter"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	public DurationFilter() {
		this.InitializeComponent();
	}
}

/// <summary>
/// <see cref="DurationFilter"/> の基底クラス。
/// </summary>
public class DurationFilterControlBase : UserControlBase<DurationFilterCreatorViewModel>;