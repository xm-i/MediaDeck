using CommunityToolkit.Mvvm.DependencyInjection;
using MediaDeck.Composition.Interfaces;
using MediaDeck.Services;
using MediaDeck.ViewModels.Panes.DetailPanes;
using MediaDeck.Views.CustomProperties;
using MediaDeck.Views.Helpers;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;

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