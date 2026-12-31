using System.Collections.Generic;
using System.Globalization;
using MediaDeck.ViewModels.Tools;
using MediaDeck.Views.Helpers;
using Microsoft.UI.Xaml;

namespace MediaDeck.Views.Tools;

/// <summary>
/// メンテナンス画面の「地理データ」タブ（地理データベース管理・一括逆ジオコーディング）の区画です。
/// </summary>
public sealed partial class GeocodingMaintenanceSection : GeocodingMaintenanceSectionUserControl {
	/// <summary>
	/// <see cref="GeocodingMaintenanceSection"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	public GeocodingMaintenanceSection() {
		this.InitializeComponent();
	}

	/// <summary>
	/// 文字列が空でないかどうかを判定します（x:Bind の関数バインディング用）。
	/// </summary>
	/// <param name="value">文字列。</param>
	/// <returns>空でない場合は <see langword="true"/>。</returns>
	public static bool HasText(string? value) {
		return !string.IsNullOrEmpty(value);
	}

	/// <summary>
	/// 文字列が空でないときだけ表示します（x:Bind の関数バインディング用）。
	/// </summary>
	/// <param name="value">文字列。</param>
	/// <returns>空でない場合は <see cref="Visibility.Visible"/>。</returns>
	public static Visibility VisibleIfText(string? value) {
		return HasText(value) ? Visibility.Visible : Visibility.Collapsed;
	}

	/// <summary>
	/// いずれかの処理が進行中かどうかを判定します（x:Bind の関数バインディング用）。
	/// </summary>
	/// <param name="isChecking">パック一覧取得中かどうか。</param>
	/// <param name="isDeleting">削除中かどうか。</param>
	/// <returns>いずれかが進行中の場合は <see langword="true"/>。</returns>
	public static bool IsWorking(bool isChecking, bool isDeleting) {
		return isChecking || isDeleting;
	}

	/// <summary>
	/// パック一覧に 1 件以上ある場合のみ表示します（x:Bind の関数バインディング用）。
	/// </summary>
	/// <param name="items">パック一覧。</param>
	/// <returns>1 件以上ある場合は <see cref="Visibility.Visible"/>。</returns>
	public static Visibility VisibleIfAny(IReadOnlyList<GeocodingPackItem>? items) {
		return items is { Count: > 0 } ? Visibility.Visible : Visibility.Collapsed;
	}

	/// <summary>
	/// 選択されたパックのダウンロード・更新・切り替えを開始します。
	/// </summary>
	/// <param name="sender">クリックされたボタン。</param>
	/// <param name="e">イベント引数。</param>
	private async void DownloadPackButton_Click(object sender, RoutedEventArgs e) {
		if (sender is not FrameworkElement { DataContext: GeocodingPackItem item } || this.ViewModel is not { } vm) {
			return;
		}
		await UiActionHelper.RunSafelyAsync(() => vm.InstallPackAsync(item), "地理データベースのダウンロード・配置");
	}

	/// <summary>
	/// 確認してから、配置済みの地理データベースを削除します。
	/// </summary>
	/// <param name="sender">クリックされたボタン。</param>
	/// <param name="e">イベント引数。</param>
	private async void DeleteDbButton_Click(object sender, RoutedEventArgs e) {
		if (this.ViewModel is not { } vm) {
			return;
		}
		await UiActionHelper.RunSafelyAsync(async () => {
			if (await ConfirmationDialogHelper.ConfirmAsync(
				this.XamlRoot,
				"Maintenance_GeocodingDeleteDialog_Title",
				stringProvider => stringProvider.GetString("Maintenance_GeocodingDeleteDialog_Content"),
				"DialogButton_Delete")) {
				await vm.DeleteDatabaseAsync();
			}
		}, "地理データベースの削除");
	}

	/// <summary>
	/// 確認してから、登録されている全座標の再逆ジオコーディングを実行します。
	/// </summary>
	/// <param name="sender">クリックされたボタン。</param>
	/// <param name="e">イベント引数。</param>
	private async void RunAllBatchButton_Click(object sender, RoutedEventArgs e) {
		if (this.ViewModel is not { } vm) {
			return;
		}
		await UiActionHelper.RunSafelyAsync(async () => {
			if (await ConfirmationDialogHelper.ConfirmAsync(
				this.XamlRoot,
				"Maintenance_GeocodingBatchRunAllDialog_Title",
				stringProvider => stringProvider.GetString(
					"Maintenance_GeocodingBatchRunAllDialog_ContentFormat",
					vm.TotalPositionsCount.ToString("N0", CultureInfo.CurrentCulture)),
				"Maintenance_GeocodingBatchRunAllDialog_PrimaryButton")) {
				await vm.RunBatchAsync(onlyUnacquired: false);
			}
		}, "一括逆ジオコーディング（全件再取得）");
	}
}

/// <summary>
/// <see cref="GeocodingMaintenanceSection"/> の基底クラス。UserControlBase を介して ViewModel プロパティを提供します。
/// </summary>
public abstract class GeocodingMaintenanceSectionUserControl : UserControlBase<GeocodingMaintenanceViewModel>;