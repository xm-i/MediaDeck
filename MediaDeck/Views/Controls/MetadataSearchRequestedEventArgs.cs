using MediaDeck.ViewModels.Panes.DetailPanes;
using Microsoft.UI.Xaml;

namespace MediaDeck.Views.Controls;

/// <summary>
/// メタデータの一覧で、値での検索を選んだときのイベントデータ。
/// </summary>
/// <param name="anchor">検索ボタン。メニューを出す位置の基準に使います。</param>
/// <param name="item">検索する項目。</param>
public sealed class MetadataSearchRequestedEventArgs(FrameworkElement anchor, MetadataDetailItem item) : EventArgs {
	/// <summary>
	/// 検索ボタン。メニューを出す位置の基準に使います。
	/// </summary>
	public FrameworkElement Anchor {
		get;
	} = anchor;

	/// <summary>
	/// 検索する項目。
	/// </summary>
	public MetadataDetailItem Item {
		get;
	} = item;
}