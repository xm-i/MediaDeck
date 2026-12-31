using MediaDeck.ViewModels.Tags;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace MediaDeck.Views.Tags;

/// <summary>
/// タグを統合するダイアログの内容（<see cref="TagMergeLine"/>）を、種類に合わせた見た目で表示するためのテンプレートセレクター。
/// </summary>
public sealed partial class TagMergeLineTemplateSelector : DataTemplateSelector {
	/// <summary>
	/// 変わらない内容用のテンプレートを取得または設定します。
	/// </summary>
	public DataTemplate? NormalTemplate {
		get;
		set;
	}

	/// <summary>
	/// 「なし」や補足用のテンプレートを取得または設定します。
	/// </summary>
	public DataTemplate? MutedTemplate {
		get;
		set;
	}

	/// <summary>
	/// 統合で増えるか、変わる内容用のテンプレートを取得または設定します。
	/// </summary>
	public DataTemplate? ChangedTemplate {
		get;
		set;
	}

	/// <summary>
	/// 統合でなくなる内容用のテンプレートを取得または設定します。
	/// </summary>
	public DataTemplate? RemovedTemplate {
		get;
		set;
	}

	/// <inheritdoc />
	protected override DataTemplate? SelectTemplateCore(object item) {
		return item is TagMergeLine line
			? line.Kind switch {
				TagMergeLineKind.Muted => this.MutedTemplate,
				TagMergeLineKind.Changed => this.ChangedTemplate,
				TagMergeLineKind.Removed => this.RemovedTemplate,
				_ => this.NormalTemplate
			}
			: base.SelectTemplateCore(item);
	}

	/// <inheritdoc />
	protected override DataTemplate? SelectTemplateCore(object item, DependencyObject container) {
		return this.SelectTemplateCore(item);
	}
}