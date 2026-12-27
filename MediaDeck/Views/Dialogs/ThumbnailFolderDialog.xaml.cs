using MediaDeck.Composition.Interfaces;
using MediaDeck.Core.Services.ThumbnailFolder;
using MediaDeck.Core.Stores.Config;
using MediaDeck.Views.Helpers;
using Microsoft.UI.Xaml.Controls;

namespace MediaDeck.Views.Dialogs;

/// <summary>
/// データの保存先が変わったときに、今と前のどちらの保存先のサムネイルを使うかを選んでもらうダイアログ。
/// 今の保存先は <see cref="ContentDialogResult.Primary"/>、前の保存先は <see cref="ContentDialogResult.Secondary"/>。
/// </summary>
public sealed partial class ThumbnailFolderDialog : ContentDialog {
	private readonly CompositeDisposable _disposable = new();

	/// <summary>
	/// <see cref="ThumbnailFolderDialog"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="relocation">今と前の保存先の状態。</param>
	/// <param name="configStore">設定ストア。</param>
	/// <param name="stringProvider">文字列リソースプロバイダー。</param>
	public ThumbnailFolderDialog(ThumbnailFolderRelocation relocation, IConfigStore configStore, IStringProvider stringProvider) {
		this.Relocation = relocation;
		this.CurrentStatus = GetStatus(relocation.HasCurrentThumbnails);
		this.PreviousStatus = GetStatus(relocation.HasPreviousThumbnails);
		this.InitializeComponent();

		ThemeHelper.BindTheme(this, configStore, this._disposable);
		this.Closed += (_, _) => this._disposable.Dispose();

		string GetStatus(bool hasThumbnails) {
			return stringProvider.GetString(hasThumbnails ? "ThumbnailFolderDialog_Found" : "ThumbnailFolderDialog_NotFound");
		}
	}

	/// <summary>
	/// 今と前の保存先の状態を取得します。
	/// </summary>
	public ThumbnailFolderRelocation Relocation {
		get;
	}

	/// <summary>
	/// 今の保存先にサムネイルがあるかどうかを表す文言を取得します。
	/// </summary>
	public string CurrentStatus {
		get;
	}

	/// <summary>
	/// 前の保存先にサムネイルがあるかどうかを表す文言を取得します。
	/// </summary>
	public string PreviousStatus {
		get;
	}

	/// <summary>
	/// どちらかを選ぶまで起動を進められないため、Esc キーなど、ボタン以外の操作では閉じないようにします。
	/// </summary>
	/// <param name="sender">ダイアログ。</param>
	/// <param name="args">閉じる操作の情報。</param>
	private void ContentDialog_Closing(ContentDialog sender, ContentDialogClosingEventArgs args) {
		args.Cancel = args.Result == ContentDialogResult.None;
	}
}