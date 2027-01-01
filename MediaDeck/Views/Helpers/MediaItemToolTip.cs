using CommunityToolkit.Mvvm.DependencyInjection;
using MediaDeck.Composition.Interfaces.MediaItemTypes.ViewModels;
using MediaDeck.Core.Models.DisplayItems;
using MediaDeck.Views.Controls;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;

namespace MediaDeck.Views.Helpers;

/// <summary>
/// 1 つのファイルを表す部品に、設定で選んだ項目のツールチップを付けるための添付プロパティ。
/// </summary>
/// <remarks>
/// 一覧には多くのファイルが並ぶため、文字列は前もって作らず、マウスカーソルが乗ったときに作る。
/// 部品の中に別のツールチップを持つもの（お気に入りのボタンなど）があるときは、その上では内側のツールチップが出る。
/// </remarks>
public static class MediaItemToolTip {
	/// <summary>
	/// ツールチップに表示するメディアアイテム ViewModel の添付プロパティ。<c>null</c> の間はツールチップを出さない。
	/// </summary>
	public static readonly DependencyProperty MediaItemProperty =
		DependencyProperty.RegisterAttached(
			"MediaItem",
			typeof(IMediaItemViewModel),
			typeof(MediaItemToolTip),
			new PropertyMetadata(null, OnMediaItemChanged));

	/// <summary>
	/// ツールチップに表示するメディアアイテム ViewModel を取得します。
	/// </summary>
	/// <param name="element">対象の部品。</param>
	/// <returns>メディアアイテム ViewModel。</returns>
	public static IMediaItemViewModel? GetMediaItem(DependencyObject element) {
		return (IMediaItemViewModel?)element.GetValue(MediaItemProperty);
	}

	/// <summary>
	/// ツールチップに表示するメディアアイテム ViewModel を設定します。
	/// </summary>
	/// <param name="element">対象の部品。</param>
	/// <param name="value">メディアアイテム ViewModel。</param>
	public static void SetMediaItem(DependencyObject element, IMediaItemViewModel? value) {
		element.SetValue(MediaItemProperty, value);
	}

	/// <summary>
	/// 初めてファイルが決まったときにツールチップを付けます。スクロールで部品が別のファイルに使い回されたときは、作成済みの文字列を作り直します。
	/// </summary>
	/// <param name="d">対象の部品。</param>
	/// <param name="e">イベント引数。</param>
	private static void OnMediaItemChanged(DependencyObject d, DependencyPropertyChangedEventArgs e) {
		if (d is not FrameworkElement element) {
			return;
		}
		if (ToolTipService.GetToolTip(element) is ToolTip toolTip) {
			if (toolTip.Content is not null) {
				UpdateContent(element, toolTip);
			}
			return;
		}
		// 開くまでの待ち時間が始まる前に文字列を作れるよう、ツールチップを付けるより先に登録する
		element.PointerEntered += OnPointerEntered;
		ToolTipService.SetToolTip(element, new ToolTip { Visibility = Visibility.Collapsed });
	}

	/// <summary>
	/// マウスカーソルが乗ったときに、ツールチップの文字列を作ります。
	/// </summary>
	/// <param name="sender">イベント発生元。</param>
	/// <param name="e">イベント引数。</param>
	private static void OnPointerEntered(object sender, PointerRoutedEventArgs e) {
		if (sender is FrameworkElement element && ToolTipService.GetToolTip(element) is ToolTip toolTip) {
			UpdateContent(element, toolTip);
		}
	}

	/// <summary>
	/// ツールチップの文字列を作り直します。表示するものがないときは、空の枠が出ないように隠します。
	/// </summary>
	/// <param name="element">対象の部品。</param>
	/// <param name="toolTip">部品に付けたツールチップ。</param>
	private static void UpdateContent(FrameworkElement element, ToolTip toolTip) {
		var text = GetMediaItem(element) is { } item && !MediaCardPart.IsDisposed(item)
			? Ioc.Default.GetRequiredService<MediaItemToolTipProvider>().GetText(item.FileModel)
			: null;
		toolTip.Content = text;
		// カーソルの出入りのイベントは内側の部品から順に届くため、内側で見えないようにしたあとにここへ来ることがある
		QuickToolTip.SetVisibility(toolTip, text is null ? Visibility.Collapsed : Visibility.Visible);
	}
}