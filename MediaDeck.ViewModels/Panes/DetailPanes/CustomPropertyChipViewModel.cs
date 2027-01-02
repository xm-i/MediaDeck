using System.Globalization;
using MediaDeck.Common.Base;
using MediaDeck.Composition.Interfaces;
using MediaDeck.Core.Models.Files.SearchConditions;

namespace MediaDeck.ViewModels.Panes.DetailPanes;

/// <summary>
/// 複数の値を入れられるカスタムプロパティの、入っている値 1 つの ViewModel。
/// </summary>
public class CustomPropertyChipViewModel : ViewModelBase {
	/// <summary>
	/// <see cref="CustomPropertyChipViewModel"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="text">値の表示</param>
	/// <param name="count">値の入ったファイルの件数</param>
	/// <param name="fileCount">選択中のファイルの件数</param>
	/// <param name="stringProvider">文字列プロバイダー</param>
	/// <param name="search">この値で検索する処理。今の条件に足すときは、追加先の行も渡す</param>
	/// <param name="copy">この値をクリップボードにコピーする処理</param>
	/// <param name="remove">値を外す処理</param>
	public CustomPropertyChipViewModel(
		string text,
		int count,
		int fileCount,
		IStringProvider stringProvider,
		Action<SearchConditionRowTarget?> search,
		Action copy,
		Action remove) {
		ArgumentNullException.ThrowIfNull(search);
		ArgumentNullException.ThrowIfNull(copy);
		ArgumentNullException.ThrowIfNull(remove);
		this.Text = text;
		this.IsPartial = count < fileCount;
		this.PartialCountText = this.IsPartial ? count.ToString("N0", CultureInfo.CurrentCulture) : string.Empty;
		this.RemoveToolTip = stringProvider.GetString("DisplayItems_RemoveFormat", text);

		var toolTipLines = new List<string> { text };
		if (fileCount > 1) {
			toolTipLines.Add(stringProvider.GetString(
				"Details_CustomProperty_ChipAssignedCountFormat",
				count.ToString("N0", CultureInfo.CurrentCulture),
				fileCount.ToString("N0", CultureInfo.CurrentCulture)));
		}
		toolTipLines.Add(stringProvider.GetString("Details_TagToolTip_Hint"));
		this.ToolTipText = string.Join(Environment.NewLine, toolTipLines);

		this.SearchCommand = new ReactiveCommand<SearchConditionRowTarget?>().AddTo(this.CompositeDisposable);
		this.SearchCommand.Subscribe(search).AddTo(this.CompositeDisposable);
		this.CopyCommand = new ReactiveCommand().AddTo(this.CompositeDisposable);
		this.CopyCommand.Subscribe(_ => copy()).AddTo(this.CompositeDisposable);
		this.RemoveCommand = new ReactiveCommand().AddTo(this.CompositeDisposable);
		this.RemoveCommand.Subscribe(_ => remove()).AddTo(this.CompositeDisposable);
	}

	/// <summary>
	/// 値の表示を取得します。
	/// </summary>
	public string Text {
		get;
	}

	/// <summary>
	/// 選択中のファイルの一部にだけ入っている値かどうかを取得します。
	/// </summary>
	public bool IsPartial {
		get;
	}

	/// <summary>
	/// 値の入ったファイルの件数を取得します。すべてのファイルに入っている場合は空文字です。
	/// </summary>
	public string PartialCountText {
		get;
	}

	/// <summary>
	/// チップの不透明度を取得します（一部付与時は視覚的に区別するため控えめに表示）。
	/// </summary>
	public double ChipOpacity {
		get {
			return this.IsPartial ? 0.78 : 1.0;
		}
	}

	/// <summary>
	/// 値を外すボタンの説明を取得します。
	/// </summary>
	public string RemoveToolTip {
		get;
	}

	/// <summary>
	/// ツールチップに表示する詳細テキストを取得します。
	/// </summary>
	public string ToolTipText {
		get;
	}

	/// <summary>
	/// この値で検索するコマンドを取得します。
	/// 引数は、今の条件に足すときの追加先です。<c>null</c> の場合は、今の条件をすべて外して検索します。
	/// </summary>
	public ReactiveCommand<SearchConditionRowTarget?> SearchCommand {
		get;
	}

	/// <summary>
	/// この値をクリップボードにコピーするコマンドを取得します。
	/// </summary>
	public ReactiveCommand CopyCommand {
		get;
	}

	/// <summary>
	/// 値を外すコマンドを取得します。
	/// </summary>
	public ReactiveCommand RemoveCommand {
		get;
	}
}