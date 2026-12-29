using System.Globalization;
using MediaDeck.Common.Base;
using MediaDeck.Composition.Interfaces;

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
	/// <param name="remove">値を外す処理</param>
	public CustomPropertyChipViewModel(string text, int count, int fileCount, IStringProvider stringProvider, Action remove) {
		this.Text = text;
		this.IsPartial = count < fileCount;
		this.PartialCountText = this.IsPartial ? count.ToString("N0", CultureInfo.CurrentCulture) : string.Empty;
		this.RemoveToolTip = stringProvider.GetString("DisplayItems_RemoveFormat", text);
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
	/// 値を外すボタンの説明を取得します。
	/// </summary>
	public string RemoveToolTip {
		get;
	}

	/// <summary>
	/// 値を外すコマンドを取得します。
	/// </summary>
	public ReactiveCommand RemoveCommand {
		get;
	}
}