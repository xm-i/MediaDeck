using Microsoft.UI.Xaml.Controls;

namespace MediaDeck.Views.Controls;

/// <summary>
/// サムネイルの隅に重ねる、中身がクラウドにしかないことを示す印。
/// </summary>
public sealed partial class CloudOnlyBadge : UserControl {
	/// <summary>
	/// <see cref="CloudOnlyBadge"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	public CloudOnlyBadge() {
		this.InitializeComponent();
	}
}