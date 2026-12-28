using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace MediaDeck.Views.Controls;

/// <summary>
/// ファイルをお気に入りに追加する・お気に入りから外す、ハートのボタン。
/// 表示だけを受け持ち、押したときの処理は置いた側が行います。ハートの大きさは <see cref="Control.FontSize"/> で指定します。
/// </summary>
public sealed partial class FavoriteButton : Button {
	/// <summary>
	/// お気に入りかどうかの依存関係プロパティ。
	/// </summary>
	public static readonly DependencyProperty IsFavoriteProperty =
		DependencyProperty.Register(
			nameof(IsFavorite),
			typeof(bool),
			typeof(FavoriteButton),
			new PropertyMetadata(false));

	/// <summary>
	/// 選択の一部だけがお気に入りかどうかの依存関係プロパティ。
	/// </summary>
	public static readonly DependencyProperty IsMixedProperty =
		DependencyProperty.Register(
			nameof(IsMixed),
			typeof(bool),
			typeof(FavoriteButton),
			new PropertyMetadata(false));

	/// <summary>
	/// <see cref="FavoriteButton"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	public FavoriteButton() {
		this.InitializeComponent();
		// 続けて 2 回押したときに、下の一覧がダブルクリックとみなしてファイルを開かないようにする
		this.DoubleTapped += (_, e) => e.Handled = true;
	}

	/// <summary>
	/// お気に入りかどうかを取得または設定します。
	/// </summary>
	public bool IsFavorite {
		get {
			return (bool)this.GetValue(IsFavoriteProperty);
		}

		set {
			this.SetValue(IsFavoriteProperty, value);
		}
	}

	/// <summary>
	/// 選択の一部だけがお気に入りかどうかを取得または設定します。
	/// </summary>
	public bool IsMixed {
		get {
			return (bool)this.GetValue(IsMixedProperty);
		}

		set {
			this.SetValue(IsMixedProperty, value);
		}
	}

	/// <summary>
	/// お気に入りでないことを表すハートの表示状態を返します。
	/// </summary>
	/// <param name="isFavorite">お気に入りかどうか。</param>
	/// <param name="isMixed">選択の一部だけがお気に入りかどうか。</param>
	/// <returns>ハートの <see cref="Visibility"/>。</returns>
	private Visibility ToOutlineVisibility(bool isFavorite, bool isMixed) {
		return isFavorite || isMixed ? Visibility.Collapsed : Visibility.Visible;
	}
}