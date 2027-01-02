using MediaDeck.ViewModels.Filters.FilterItemCreators;

namespace MediaDeck.Views.Filters.FilterItemCreators;

/// <summary>
/// 日時フィルター入力用コントロール。
/// </summary>
public partial class DateTimeFilter {
	/// <summary>
	/// <see cref="DateTimeFilter"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	public DateTimeFilter() {
		this.InitializeComponent();
	}
}

/// <summary>
/// <see cref="DateTimeFilter"/> の基底クラス。
/// </summary>
public class DateTimeFilterControlBase : UserControlBase<DateTimeFilterCreatorViewModel>;