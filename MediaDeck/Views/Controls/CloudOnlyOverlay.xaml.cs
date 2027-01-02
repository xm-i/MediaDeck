using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace MediaDeck.Views.Controls;

/// <summary>
/// クラウドのみで、サムネイルがまだない項目に重ねて表示する共通オーバーレイ。
/// </summary>
public sealed partial class CloudOnlyOverlay : UserControl {
	/// <summary>
	/// アイコンのみのコンパクト表示にするかどうかの依存関係プロパティ。
	/// </summary>
	public static readonly DependencyProperty IsCompactProperty =
		DependencyProperty.Register(
			nameof(IsCompact),
			typeof(bool),
			typeof(CloudOnlyOverlay),
			new PropertyMetadata(false));

	/// <summary>
	/// <see cref="CloudOnlyOverlay"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	public CloudOnlyOverlay() {
		this.InitializeComponent();
	}

	/// <summary>
	/// ラベルを省略してアイコンのみを表示するかどうかを取得または設定します。
	/// </summary>
	public bool IsCompact {
		get {
			return (bool)this.GetValue(IsCompactProperty);
		}

		set {
			this.SetValue(IsCompactProperty, value);
		}
	}

	/// <summary>
	/// ラベルの表示状態を返します。
	/// </summary>
	/// <param name="isCompact">コンパクト表示かどうか。</param>
	/// <returns>ラベルの <see cref="Visibility"/>。</returns>
	private Visibility ToLabelVisibility(bool isCompact) {
		return isCompact ? Visibility.Collapsed : Visibility.Visible;
	}
}