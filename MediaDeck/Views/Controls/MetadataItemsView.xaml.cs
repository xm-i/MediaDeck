using System.Collections.Generic;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.DependencyInjection;
using MediaDeck.Core.Stores.Config;
using MediaDeck.ViewModels.Panes.DetailPanes;
using MediaDeck.Views.Dialogs;
using MediaDeck.Views.Helpers;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace MediaDeck.Views.Controls;

/// <summary>
/// 項目名と値を、幅に応じて 1〜2 列に並べるメタデータの一覧。詳細ペインと、ビューアのページの情報で共通です。
/// 値のコピーと全文の表示を受け持ち、値での検索は置いた側が行います。
/// </summary>
public sealed partial class MetadataItemsView : UserControl {
	/// <summary>
	/// 並べる項目の依存関係プロパティ。
	/// </summary>
	public static readonly DependencyProperty ItemsSourceProperty =
		DependencyProperty.Register(
			nameof(ItemsSource),
			typeof(IReadOnlyList<MetadataDetailItem>),
			typeof(MetadataItemsView),
			new PropertyMetadata(null));

	/// <summary>
	/// 項目への操作を受け持つ ViewModel の依存関係プロパティ。
	/// </summary>
	public static readonly DependencyProperty ActionsProperty =
		DependencyProperty.Register(
			nameof(Actions),
			typeof(IMetadataItemActions),
			typeof(MetadataItemsView),
			new PropertyMetadata(null));

	/// <summary>
	/// <see cref="MetadataItemsView"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	public MetadataItemsView() {
		this.InitializeComponent();
	}

	/// <summary>
	/// 検索できる項目の検索ボタンが押されたときに発生します。
	/// </summary>
	public event EventHandler<MetadataSearchRequestedEventArgs>? SearchRequested;

	/// <summary>
	/// 並べる項目を取得または設定します。
	/// </summary>
	public IReadOnlyList<MetadataDetailItem>? ItemsSource {
		get {
			return (IReadOnlyList<MetadataDetailItem>?)this.GetValue(ItemsSourceProperty);
		}

		set {
			this.SetValue(ItemsSourceProperty, value);
		}
	}

	/// <summary>
	/// 項目への操作を受け持つ ViewModel を取得または設定します。
	/// </summary>
	public IMetadataItemActions? Actions {
		get {
			return (IMetadataItemActions?)this.GetValue(ActionsProperty);
		}

		set {
			this.SetValue(ActionsProperty, value);
		}
	}

	/// <summary>
	/// 検索ボタンが押されたときに、置いた側へ伝えます。
	/// </summary>
	/// <param name="sender">イベント発生元のボタン。</param>
	/// <param name="e">イベント引数。</param>
	private void SearchMetadataButton_Click(object sender, RoutedEventArgs e) {
		if (sender is FrameworkElement { Tag: MetadataDetailItem item } button) {
			this.SearchRequested?.Invoke(this, new MetadataSearchRequestedEventArgs(button, item));
		}
	}

	/// <summary>
	/// コピーボタンが押されたときに、その値をコピーします。
	/// </summary>
	/// <param name="sender">イベント発生元のボタン。</param>
	/// <param name="e">イベント引数。</param>
	private void CopyValueButton_Click(object sender, RoutedEventArgs e) {
		if (sender is FrameworkElement { Tag: MetadataDetailItem item }) {
			this.Actions?.CopyMetadata(item);
		}
	}

	/// <summary>
	/// 「全文を表示」が押されたときに、全文のダイアログを開きます。
	/// </summary>
	/// <param name="sender">イベント発生元のボタン。</param>
	/// <param name="e">イベント引数。</param>
	private async void ShowMetadataValueButton_Click(object sender, RoutedEventArgs e) {
		if (sender is FrameworkElement { Tag: MetadataDetailItem item }) {
			await UiActionHelper.RunSafelyAsync(() => this.ShowMetadataValueAsync(item), "メタデータの全文の表示");
		}
	}

	/// <summary>
	/// 項目の全文のダイアログを開き、閉じるまで待ちます。
	/// </summary>
	/// <param name="item">対象の項目。</param>
	/// <returns>ダイアログが閉じるまでのタスク。</returns>
	private async Task ShowMetadataValueAsync(MetadataDetailItem item) {
		if (this.Actions is not { } actions || this.XamlRoot is not { } xamlRoot) {
			return;
		}
		using var dialogViewModel = actions.CreateMetadataValueDialogViewModel(item);
		var dialog = new MetadataValueDialog(dialogViewModel, Ioc.Default.GetRequiredService<IConfigStore>()) {
			XamlRoot = xamlRoot,
		};
		await ContentDialogGuard.ShowAsync(dialog);
	}
}