using System.Globalization;
using MediaDeck.Common.Base;
using MediaDeck.Common.Utilities;
using MediaDeck.Composition.Interfaces;
using MediaDeck.Composition.Interfaces.Services;
using MediaDeck.Core.Models.Files.SearchConditions;

namespace MediaDeck.ViewModels.Dialogs;

/// <summary>
/// メタデータ 1 項目の全文を表示するダイアログの ViewModel。
/// </summary>
/// <remarks>
/// 値は数 MB になることがある。DI から取り出すと、破棄したあともコンテナーが参照を持ち続けて値がメモリに残るため、開くたびに直接作る。
/// </remarks>
public class MetadataValueDialogViewModel : ViewModelBase {
	/// <summary>
	/// 表示する文字数の上限。ComfyUI のワークフローのような巨大な値で、画面の描画が止まらないようにする。
	/// </summary>
	public const int MaxDisplayLength = 100_000;

	/// <summary>
	/// 折り返さないときに表示する、1 行の文字数の上限。改行のない JSON のような長い行をそのまま渡すと、TextBox はその行を表示できず空白にするため、ここで改行する。
	/// </summary>
	public const int MaxUnwrappedLineLength = 2_000;

	/// <summary>
	/// <see cref="MetadataValueDialogViewModel"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="key">メタデータのキー。</param>
	/// <param name="value">メタデータの値の全文。</param>
	/// <param name="clipboardService">クリップボード操作サービス。</param>
	/// <param name="stringProvider">文字列プロバイダー。</param>
	public MetadataValueDialogViewModel(string key, string value, IClipboardService clipboardService, IStringProvider stringProvider) {
		this.Key = key;
		this.DisplayName = MetadataKeyDisplayHelper.GetDisplayName(key, stringProvider);
		var text = TextPreview.TakeStart(value, MaxDisplayLength);
		var unwrappedText = TextPreview.BreakLongLines(text, MaxUnwrappedLineLength);
		this.IsDisplayTruncated = text.Length < value.Length;
		this.TruncationNotice = this.IsDisplayTruncated
			? stringProvider.GetString("MetadataValueDialog_TruncatedFormat", MaxDisplayLength.ToString("N0", CultureInfo.CurrentCulture))
			: string.Empty;
		this.LineBreakNotice = stringProvider.GetString("MetadataValueDialog_LineBreakFormat", MaxUnwrappedLineLength.ToString("N0", CultureInfo.CurrentCulture));

		this.CopyCommand.AddTo(this.CompositeDisposable);
		this.CopyCommand.Subscribe(_ => clipboardService.SetText(value)).AddTo(this.CompositeDisposable);
		this.IsWordWrapEnabled.AddTo(this.CompositeDisposable);
		this.DisplayText = this.IsWordWrapEnabled
			.Select(x => x ? text : unwrappedText)
			.ToBindableReactiveProperty(text)
			.AddTo(this.CompositeDisposable);
		this.IsLineBreakNoticeVisible = this.IsWordWrapEnabled
			.Select(x => !x && unwrappedText.Length > text.Length)
			.ToBindableReactiveProperty()
			.AddTo(this.CompositeDisposable);
	}

	/// <summary>
	/// メタデータの元のキー。
	/// </summary>
	public string Key {
		get;
	}

	/// <summary>
	/// キーの表示名。表示名がないキーでは、元のキーと同じになる。
	/// </summary>
	public string DisplayName {
		get;
	}

	/// <summary>
	/// 元のキーを、表示名とは別に表示するかどうか。
	/// </summary>
	public bool ShowsKey {
		get {
			return this.Key != this.DisplayName;
		}
	}

	/// <summary>
	/// 表示する本文。<see cref="MaxDisplayLength"/> を超える分は含まない。折り返さないときは、<see cref="MaxUnwrappedLineLength"/> を超える行を改行してある。
	/// </summary>
	public BindableReactiveProperty<string> DisplayText {
		get;
	}

	/// <summary>
	/// 本文の続きを省略しているかどうか。
	/// </summary>
	public bool IsDisplayTruncated {
		get;
	}

	/// <summary>
	/// 本文の続きを省略していることの説明。省略していない場合は空文字列。
	/// </summary>
	public string TruncationNotice {
		get;
	}

	/// <summary>
	/// 折り返さないときに、長い行を改行して表示していることの説明。
	/// </summary>
	public string LineBreakNotice {
		get;
	}

	/// <summary>
	/// <see cref="LineBreakNotice"/> を表示するかどうか。
	/// </summary>
	public BindableReactiveProperty<bool> IsLineBreakNoticeVisible {
		get;
	}

	/// <summary>
	/// 本文を、表示欄の幅で折り返すかどうか。
	/// </summary>
	public BindableReactiveProperty<bool> IsWordWrapEnabled {
		get;
	} = new(true);

	/// <summary>
	/// 値の全文をクリップボードにコピーするコマンド。表示を省略しているときも、全文をコピーする。
	/// </summary>
	public ReactiveCommand CopyCommand {
		get;
	} = new();
}