using MediaDeck.ViewModels.Filters.FilterItemCreators;

namespace MediaDeck.Views.Filters.FilterItemCreators;

/// <summary>
/// ファイルサイズフィルター入力用コントロール。
/// </summary>
public partial class FileSizeFilter {
	/// <summary>
	/// <see cref="FileSizeFilter"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	public FileSizeFilter() {
		this.InitializeComponent();
	}
}

/// <summary>
/// <see cref="FileSizeFilter"/> の基底クラス。
/// </summary>
public class FileSizeFilterControlBase : UserControlBase<FileSizeFilterCreatorViewModel>;