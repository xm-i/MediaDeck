using System.Globalization;

using CommunityToolkit.Mvvm.DependencyInjection;

using MediaDeck.Common.Utilities;
using MediaDeck.Composition.Interfaces;
using MediaDeck.Composition.Stores.State.Model;

namespace MediaDeck.Views.Helpers;

/// <summary>
/// 複数の値を 1 つの書式キーで組み立てる、XAML の関数バインディング（<c>x:Bind</c>）用のヘルパー。
/// </summary>
/// <remarks>
/// 数と接尾辞を別の <c>Run</c> や <c>TextBlock</c> に分けると、語順・複数形・空白を言語ごとに直せないため、1 つの文字列にして表示する。
/// </remarks>
public static class LocalizedTextHelper {
	/// <summary>
	/// フォルダのスキャンの進み具合（例: <c>5/10 items completed</c>）を作ります。
	/// </summary>
	/// <param name="processed">処理済みの件数。</param>
	/// <param name="total">全体の件数。</param>
	/// <returns>表示用の文字列。</returns>
	public static string ScanProgress(long processed, long total) {
		return GetPluralString("FolderManager_ScanProgressFormat", total, FormatNumber(processed), FormatNumber(total));
	}

	/// <summary>
	/// 件数を汎用の件数の書式（例: <c>10 items</c>、<c>10 件</c>）で表示用の文字列にします。
	/// </summary>
	/// <param name="count">件数。</param>
	/// <returns>表示用の文字列。</returns>
	public static string ItemCount(long count) {
		return GetPluralString("Common_ItemCountFormat", count, FormatNumber(count));
	}

	/// <summary>
	/// ファイルの同期確認で表示中の変更の件数（例: <c>Showing: 10 items</c>）を作ります。
	/// </summary>
	/// <remarks>
	/// Window の XAML では <c>x:Bind</c> にコンバーターを指定できない（生成コードがエラーになる）ため、関数バインディングで使う。
	/// </remarks>
	/// <param name="count">表示中の件数。</param>
	/// <returns>表示用の文字列。</returns>
	public static string FileChangeShowingCount(int count) {
		return GetPluralString("FileChangeSync_ShowingFormat", count, FormatNumber(count));
	}

	/// <summary>
	/// 重複ファイルのグループの件数と合計サイズ（例: <c>3 files · 1.50 MB</c>）を作ります。
	/// </summary>
	/// <param name="fileCount">ファイル数。</param>
	/// <param name="fileSize">合計サイズ（バイト）。</param>
	/// <returns>表示用の文字列。</returns>
	public static string DuplicateFileCountAndSize(int fileCount, long fileSize) {
		return GetPluralString("Duplicate_FileCountAndSizeFormat", fileCount, FormatNumber(fileCount), FileSizeText.Format(fileSize));
	}

	/// <summary>
	/// 重複ファイルのグループの件数と 1 ファイルあたりのサイズ（例: <c>3 files · 1.50 MB each</c>）を作ります。
	/// </summary>
	/// <param name="fileCount">ファイル数。</param>
	/// <param name="fileSize">1 ファイルあたりのサイズ（バイト）。</param>
	/// <returns>表示用の文字列。</returns>
	public static string DuplicateFileCountAndEachSize(int fileCount, long fileSize) {
		return GetPluralString("Duplicate_FileCountAndEachSizeFormat", fileCount, FormatNumber(fileCount), FileSizeText.Format(fileSize));
	}

	/// <summary>
	/// 進み具合と進捗率（例: <c>5 / 10 (50%)</c>、日本語では <c>5 / 10（50%）</c>）を作ります。
	/// </summary>
	/// <param name="completed">完了した件数。</param>
	/// <param name="total">全体の件数。</param>
	/// <param name="percentage">表示用の進捗率。</param>
	/// <returns>表示用の文字列。</returns>
	public static string ProgressWithPercentage(int completed, int total, string percentage) {
		var progress = $"{FormatNumber(completed)} / {FormatNumber(total)}";
		var provider = Ioc.Default.GetService<IStringProvider>();
		return provider?.FormatParenthesized(progress, percentage) ?? $"{progress} ({percentage})";
	}

	/// <summary>
	/// 表示方法（折り返し・一覧・詳細・地図・カレンダー）の切り替えボタンに出す、見え方の説明を取得します。
	/// </summary>
	/// <param name="viewerType">表示方法の種類。</param>
	/// <returns>ツールチップの文字列。</returns>
	public static string ViewerTypeToolTip(ViewerType viewerType) {
		var provider = Ioc.Default.GetService<IStringProvider>();
		return provider?.GetString($"ViewerType_{viewerType}_ToolTip") ?? viewerType.ToString();
	}

	/// <summary>
	/// 数値を現在のカルチャの桁区切りで表示用の文字列にします。
	/// </summary>
	/// <param name="value">数値。</param>
	/// <returns>表示用の文字列。</returns>
	private static string FormatNumber(long value) {
		return value.ToString("N0", CultureInfo.CurrentCulture);
	}

	/// <summary>
	/// 複数形の文言を取得します。文字列プロバイダーがない場合は引数をつなげて返します。
	/// </summary>
	/// <param name="baseKey">複数形のベースキー。</param>
	/// <param name="count">複数形の判定に使う数。</param>
	/// <param name="args">書式の引数。</param>
	/// <returns>表示用の文字列。</returns>
	private static string GetPluralString(string baseKey, long count, params object?[] args) {
		var provider = Ioc.Default.GetService<IStringProvider>();
		return provider?.GetPluralString(baseKey, count, args) ?? string.Join(" ", args);
	}
}