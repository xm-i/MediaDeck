using MediaDeck.ViewModels.Tools;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace MediaDeck.Views.Tools;

/// <summary>
/// 付ける評価とタグを選ぶ一覧の、見出しと行を表示するためのテンプレートセレクター。
/// </summary>
public sealed partial class AnnotationImportOptionTemplateSelector : DataTemplateSelector {
	/// <summary>
	/// 見出し用のテンプレートを取得または設定します。
	/// </summary>
	public DataTemplate? HeaderTemplate {
		get;
		set;
	}

	/// <summary>
	/// 評価かタグの行用のテンプレートを取得または設定します。
	/// </summary>
	public DataTemplate? OptionTemplate {
		get;
		set;
	}

	/// <inheritdoc />
	protected override DataTemplate? SelectTemplateCore(object item) {
		return item switch {
			AnnotationImportOptionHeader => this.HeaderTemplate,
			AnnotationImportOptionViewModel => this.OptionTemplate,
			_ => base.SelectTemplateCore(item)
		};
	}

	/// <inheritdoc />
	protected override DataTemplate? SelectTemplateCore(object item, DependencyObject container) {
		return this.SelectTemplateCore(item);
	}
}