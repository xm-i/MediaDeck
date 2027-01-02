using MediaDeck.ViewModels.Tools;
using Microsoft.UI.Xaml;

namespace MediaDeck.Views.Tools;

/// <summary>
/// 評価とキーワードの取り込みの、対象・調べた結果・取り込むものを表示するビュー。
/// </summary>
public sealed partial class AnnotationImportContent : AnnotationImportContentUserControl {
	/// <summary>
	/// <see cref="AnnotationImportContent"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	public AnnotationImportContent() {
		this.InitializeComponent();
	}

	/// <summary>
	/// 文字列が空でないかどうかを判定します（x:Bind の関数バインディング用）。
	/// </summary>
	/// <param name="value">文字列</param>
	/// <returns>空でない場合は true</returns>
	public static bool HasText(string? value) {
		return !string.IsNullOrEmpty(value);
	}

	/// <summary>
	/// 文字列が空でないときだけ表示します（x:Bind の関数バインディング用）。
	/// </summary>
	/// <param name="value">文字列</param>
	/// <returns>空でない場合は Visible</returns>
	public static Visibility VisibleIfText(string? value) {
		return HasText(value) ? Visibility.Visible : Visibility.Collapsed;
	}
}

/// <summary>
/// AnnotationImportContent の基底クラス。UserControlBase を介して ViewModel プロパティを提供します。
/// </summary>
public abstract class AnnotationImportContentUserControl : UserControlBase<AnnotationImportViewModel>;