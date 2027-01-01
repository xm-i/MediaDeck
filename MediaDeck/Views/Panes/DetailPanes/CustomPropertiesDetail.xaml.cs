using CommunityToolkit.Mvvm.DependencyInjection;
using MediaDeck.Composition.Interfaces;
using MediaDeck.Services;
using MediaDeck.ViewModels.Panes.DetailPanes;
using MediaDeck.Views.CustomProperties;
using MediaDeck.Views.Helpers;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;

namespace MediaDeck.Views.Panes.DetailPanes;

/// <summary>
/// 詳細ペインの、カスタムプロパティの値を表示して入力する欄。
/// </summary>
public sealed partial class CustomPropertiesDetail {
	/// <summary>
	/// <see cref="CustomPropertiesDetail"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	public CustomPropertiesDetail() {
		this.InitializeComponent();
	}

	/// <summary>
	/// 追加したプロパティにすぐ値を入れられるよう、入力欄にフォーカスを移します。
	/// </summary>
	/// <param name="sender">表示された入力欄のパネル</param>
	/// <param name="e">イベント引数</param>
	private void InputPanel_Loaded(object sender, RoutedEventArgs e) {
		if (sender is FrameworkElement { Tag: CustomPropertyDetailItemViewModel { IsNew: true } item } panel) {
			item.IsNew = false;
			(FocusManager.FindFirstFocusableElement(panel) as Control)?.Focus(FocusState.Programmatic);
			// フォーカスを移しただけでは、入力欄が端の影に隠れる位置で止まることがある
			panel.StartBringIntoView(new BringIntoViewOptions { VerticalAlignmentRatio = 0.5 });
		}
	}

	/// <summary>
	/// Enter を押したときに、入力欄を離れなくても保存します。
	/// </summary>
	/// <param name="sender">キーが押された入力欄</param>
	/// <param name="e">イベント引数</param>
	private void ValueTextBox_KeyDown(object sender, KeyRoutedEventArgs e) {
		if (KeyboardInputHelper.IsPlainEnter(e) && sender is FrameworkElement { Tag: CustomPropertyDetailItemViewModel item }) {
			e.Handled = true;
			item.Commit();
		}
	}

	/// <summary>
	/// 入力欄からフォーカスが外れたとき（または入力欄が破棄されるとき）に保存します。
	/// </summary>
	/// <param name="sender">入力欄</param>
	/// <param name="e">イベント引数</param>
	private void ValueTextBox_LostFocus(object sender, RoutedEventArgs e) {
		if (sender is FrameworkElement { Tag: CustomPropertyDetailItemViewModel item }) {
			item.Commit();
		}
	}

	/// <summary>
	/// 「プロパティを追加」のメニューを、そのとき追加できるプロパティで作り直します。
	/// </summary>
	/// <param name="sender">メニュー</param>
	/// <param name="e">イベント引数</param>
	private void AddPropertyMenu_Opening(object? sender, object e) {
		this.AddPropertyMenu.Items.Clear();
		if (this.ViewModel is not { } vm) {
			return;
		}
		foreach (var candidate in vm.Candidates.Value) {
			var item = new MenuFlyoutItem {
				Text = candidate.Name,
				Icon = new FontIcon { Glyph = candidate.IconGlyph },
				// 値の種類は、ショートカットキーの表示欄を使って右端に小さく出す
				KeyboardAcceleratorTextOverride = candidate.SummaryText,
			};
			item.Click += (_, _) => vm.AddProperty(candidate.Id);
			this.AddPropertyMenu.Items.Add(item);
		}
		if (this.AddPropertyMenu.Items.Count > 0) {
			this.AddPropertyMenu.Items.Add(new MenuFlyoutSeparator());
		}
		var createItem = new MenuFlyoutItem {
			Text = Ioc.Default.GetRequiredService<IStringProvider>().GetString("Details_CustomProperty_CreateNew"),
			Icon = new FontIcon { Glyph = "\uE710" },
		};
		createItem.Click += (_, _) => this.CreateNewProperty();
		this.AddPropertyMenu.Items.Add(createItem);
	}

	/// <summary>
	/// 値のチップがダブルタップされたときに、その値で検索します。チップ内のボタン（×）上の操作は無視します。
	/// </summary>
	/// <param name="sender">イベント発生元の要素。</param>
	/// <param name="e">イベント引数。</param>
	private void Chip_DoubleTapped(object sender, DoubleTappedRoutedEventArgs e) {
		if (sender is not FrameworkElement { Tag: CustomPropertyChipViewModel chip } root) {
			return;
		}
		if (IsFromChildButton(e.OriginalSource as DependencyObject, root)) {
			return;
		}
		chip.SearchCommand.Execute(R3.Unit.Default);
	}

	/// <summary>
	/// 値のチップ上でコンテキストメニューが要求されたときに、アタッチされたメニューを表示します。
	/// </summary>
	/// <param name="sender">イベント発生元の要素。</param>
	/// <param name="args">イベント引数。</param>
	private void Chip_ContextRequested(UIElement sender, ContextRequestedEventArgs args) {
		if (sender is not FrameworkElement element || FlyoutBase.GetAttachedFlyout(element) is not { } flyout) {
			return;
		}

		if (args.TryGetPosition(element, out var point)) {
			flyout.ShowAt(element, new FlyoutShowOptions { Position = point });
		} else {
			flyout.ShowAt(element);
		}

		args.Handled = true;
	}

	/// <summary>
	/// コンテキストメニューから「この値で検索」が選択されたときの処理。
	/// </summary>
	/// <param name="sender">イベント発生元の要素。</param>
	/// <param name="e">イベント引数。</param>
	private void SearchChipMenuItem_Click(object sender, RoutedEventArgs e) {
		if (sender is FrameworkElement { Tag: CustomPropertyChipViewModel chip }) {
			chip.SearchCommand.Execute(R3.Unit.Default);
		}
	}

	/// <summary>
	/// コンテキストメニューから「値をコピー」が選択されたときの処理。
	/// </summary>
	/// <param name="sender">イベント発生元の要素。</param>
	/// <param name="e">イベント引数。</param>
	private void CopyChipMenuItem_Click(object sender, RoutedEventArgs e) {
		if (sender is FrameworkElement { Tag: CustomPropertyChipViewModel chip }) {
			chip.CopyCommand.Execute(R3.Unit.Default);
		}
	}

	/// <summary>
	/// コンテキストメニューから「値を外す」が選択されたときの処理。
	/// </summary>
	/// <param name="sender">イベント発生元の要素。</param>
	/// <param name="e">イベント引数。</param>
	private void RemoveChipMenuItem_Click(object sender, RoutedEventArgs e) {
		if (sender is FrameworkElement { Tag: CustomPropertyChipViewModel chip }) {
			chip.RemoveCommand.Execute(R3.Unit.Default);
		}
	}

	/// <summary>
	/// 発生元の要素から指定した親要素までの間にボタンがあるかどうかを判定します。
	/// </summary>
	/// <param name="source">イベントの発生元。</param>
	/// <param name="stopAt">探索を止める親要素。</param>
	/// <returns>ボタン内の操作であれば <see langword="true"/>。</returns>
	private static bool IsFromChildButton(DependencyObject? source, DependencyObject stopAt) {
		var current = source;
		while (current is not null && !ReferenceEquals(current, stopAt)) {
			if (current is ButtonBase) {
				return true;
			}
			current = VisualTreeHelper.GetParent(current);
		}
		return false;
	}

	/// <summary>
	/// カスタムプロパティ管理画面を開き、新しいプロパティを追加します。
	/// </summary>
	private void CreateNewProperty() {
		Ioc.Default.GetRequiredService<IWindowService>()
			.ActivateCentered<CustomPropertyManagerWindow>(this, window => window.ViewModel.AddCommand.Execute(R3.Unit.Default));
	}
}

/// <summary>
/// <see cref="CustomPropertiesDetail"/> の基底クラス。UserControlBase を介して ViewModel プロパティを提供します。
/// </summary>
public abstract class CustomPropertiesDetailUserControl : UserControlBase<CustomPropertiesDetailViewModel>;