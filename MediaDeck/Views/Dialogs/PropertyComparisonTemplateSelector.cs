using MediaDeck.Core.Models.Files.SearchConditions;
using MediaDeck.ViewModels.Dialogs;

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace MediaDeck.Views.Dialogs;

public sealed class PropertyComparisonTemplateSelector : DataTemplateSelector {
	public DataTemplate? StringTemplate {
		get; set;
	}
	/// <summary>
	/// ファイルサイズ（「400MB」などの単位付き入力）用のテンプレートを取得または設定します。
	/// </summary>
	public DataTemplate? FileSizeTemplate {
		get; set;
	}
	/// <summary>
	/// 再生時間（「10:00」「10m」「600」などの形式入力）用のテンプレートを取得または設定します。
	/// </summary>
	public DataTemplate? DurationTemplate {
		get; set;
	}
	public DataTemplate? NumberTemplate {
		get; set;
	}
	public DataTemplate? DateTimeTemplate {
		get; set;
	}
	/// <summary>
	/// 値を選択肢から選ぶプロパティ（列挙値、はい・いいえ）用のテンプレートを取得または設定します。
	/// </summary>
	public DataTemplate? ChoiceTemplate {
		get; set;
	}

	protected override DataTemplate? SelectTemplateCore(object item, DependencyObject container) {
		if (item is PropertyComparisonDialogViewModel vm) {
			return vm.Descriptor.InputKind switch {
				MediaItemPropertyInputKind.FileSize => this.FileSizeTemplate,
				MediaItemPropertyInputKind.Duration => this.DurationTemplate,
				MediaItemPropertyInputKind.Enum or MediaItemPropertyInputKind.Boolean => this.ChoiceTemplate,
				MediaItemPropertyInputKind.DateTime => this.DateTimeTemplate,
				MediaItemPropertyInputKind.Number => this.NumberTemplate,
				_ => this.StringTemplate,
			};
		}
		return base.SelectTemplateCore(item, container);
	}
}