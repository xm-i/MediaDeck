using MediaDeck.Composition.Constants;
using MediaDeck.Core.Models.DisplayItems;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace MediaDeck.Views.Controls;

/// <summary>
/// グリッドのカードに表示する 1 項目分の、アイコンと文字の部品。
/// </summary>
internal sealed class MediaCardItemElement {
	private readonly TextBlock _textBlock;
	private readonly FontIcon? _icon;

	/// <summary>
	/// <see cref="MediaCardItemElement"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="itemId">項目の ID。</param>
	/// <param name="textStyleKey">文字のスタイルのリソースキー。</param>
	/// <param name="iconStyleKey">評価とお気に入りを除く、アイコンのスタイルのリソースキー。</param>
	/// <param name="rateIconStyleKey">評価のアイコンのスタイルのリソースキー。</param>
	/// <param name="favoriteIconStyleKey">お気に入りのアイコンのスタイルのリソースキー。</param>
	public MediaCardItemElement(
		string itemId,
		string textStyleKey,
		string iconStyleKey,
		string rateIconStyleKey = "MediaCardRateIconStyle",
		string favoriteIconStyleKey = "MediaCardFavoriteIconStyle") {
		this.ItemId = itemId;
		this._textBlock = new TextBlock { Style = GetStyle(textStyleKey) };
		if (!MediaCardItemFormatter.HasGlyph(itemId)) {
			this.Element = this._textBlock;
			return;
		}

		this._icon = new FontIcon {
			Style = GetStyle(itemId switch {
				DisplayItemIds.Rate => rateIconStyleKey,
				DisplayItemIds.Favorite => favoriteIconStyleKey,
				_ => iconStyleKey,
			}),
		};
		this.Element = new StackPanel {
			Orientation = Orientation.Horizontal,
			Spacing = 4,
			Children = { this._icon, this._textBlock },
		};
	}

	/// <summary>
	/// 項目の ID を取得します。
	/// </summary>
	public string ItemId {
		get;
	}

	/// <summary>
	/// 画面に置く要素を取得します。
	/// </summary>
	public FrameworkElement Element {
		get;
	}

	/// <summary>
	/// 表示する内容を書き換えます。値がないときは要素を隠します。
	/// </summary>
	/// <param name="content">表示する内容。</param>
	/// <returns>表示するものがある場合は <c>true</c>。</returns>
	public bool Update(MediaCardItemText content) {
		this._textBlock.Text = content.Text;
		if (this._icon is not null) {
			this._textBlock.Visibility = content.Text.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
			this._icon.Glyph = content.Glyph ?? string.Empty;
		}
		this.Element.Visibility = content.IsEmpty ? Visibility.Collapsed : Visibility.Visible;
		return !content.IsEmpty;
	}

	/// <summary>
	/// アプリのリソースからスタイルを取得します。
	/// </summary>
	/// <param name="key">リソースキー。</param>
	/// <returns>スタイル。</returns>
	public static Style? GetStyle(string key) {
		return Application.Current.Resources[key] as Style;
	}
}