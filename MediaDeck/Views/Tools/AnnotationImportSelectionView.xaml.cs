using System.Collections.Generic;
using System.Globalization;
using MediaDeck.ViewModels.Tools;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace MediaDeck.Views.Tools;

/// <summary>
/// 評価とキーワードの取り込みで、左の一覧で選んだファイルに付ける評価とタグを、右で選ぶビュー。
/// </summary>
public sealed partial class AnnotationImportSelectionView : AnnotationImportSelectionViewUserControl {
	/// <summary>
	/// <see cref="AnnotationImportSelectionView"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	public AnnotationImportSelectionView() {
		this.InitializeComponent();
	}

	/// <summary>
	/// ファイルの数を桁区切りの文字列にします（x:Bind の関数バインディング用）。
	/// </summary>
	/// <param name="files">ファイル</param>
	/// <returns>ファイルの数</returns>
	public static string FormatCount(IReadOnlyList<AnnotationImportFileViewModel>? files) {
		return (files?.Count ?? 0).ToString("N0", CultureInfo.CurrentCulture);
	}

	/// <summary>
	/// 一覧の選択が変わったときに、選んでいるファイル（複数可）を ViewModel へ伝えます。
	/// </summary>
	/// <param name="sender">イベント送信元</param>
	/// <param name="e">イベント引数</param>
	private void FileList_SelectionChanged(object sender, SelectionChangedEventArgs e) {
		// ListView の SelectedItems は x:Bind でバインドできないため、選択の変化をここで反映する
		// WinRT のトリミング・AOT に対応するため、コレクション式ではなく具体的な配列を渡す
		this.ViewModel?.SelectedFiles.Value = this.FileList.SelectedItems.OfType<AnnotationImportFileViewModel>().ToArray();
	}

	/// <summary>
	/// すべてのファイルを選びます。
	/// </summary>
	/// <param name="sender">イベント送信元</param>
	/// <param name="e">イベント引数</param>
	private void SelectAllButton_Click(object sender, RoutedEventArgs e) {
		this.FileList.SelectAll();
	}
}

/// <summary>
/// AnnotationImportSelectionView の基底クラス。UserControlBase を介して ViewModel プロパティを提供します。
/// </summary>
public abstract class AnnotationImportSelectionViewUserControl : UserControlBase<AnnotationImportSelectionViewModel>;