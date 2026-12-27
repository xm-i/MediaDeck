using MediaDeck.ViewModels.Thumbnails;

using Microsoft.UI.Xaml;

namespace MediaDeck.Views.Thumbnails;

/// <summary>
/// 一括サムネイル再生成ウィンドウの <c>x:Bind</c> 関数バインディング用 UI ヘルパー。
/// </summary>
public static class BulkThumbnailUiHelper {
	/// <summary>
	/// 処理状態が未処理の場合に <see cref="Visibility.Visible"/> を返します。
	/// </summary>
	/// <param name="status">アイテムの処理状態。</param>
	/// <returns>表示状態。</returns>
	public static Visibility PendingToVisibility(BulkRegenerationStatus status) {
		return status == BulkRegenerationStatus.Pending ? Visibility.Visible : Visibility.Collapsed;
	}

	/// <summary>
	/// 処理状態が処理中の場合に <see cref="Visibility.Visible"/> を返します。
	/// </summary>
	/// <param name="status">アイテムの処理状態。</param>
	/// <returns>表示状態。</returns>
	public static Visibility ProcessingToVisibility(BulkRegenerationStatus status) {
		return status == BulkRegenerationStatus.Processing ? Visibility.Visible : Visibility.Collapsed;
	}

	/// <summary>
	/// 処理状態が完了の場合に <see cref="Visibility.Visible"/> を返します。
	/// </summary>
	/// <param name="status">アイテムの処理状態。</param>
	/// <returns>表示状態。</returns>
	public static Visibility CompletedToVisibility(BulkRegenerationStatus status) {
		return status == BulkRegenerationStatus.Completed ? Visibility.Visible : Visibility.Collapsed;
	}

	/// <summary>
	/// 処理状態が失敗の場合に <see cref="Visibility.Visible"/> を返します。
	/// </summary>
	/// <param name="status">アイテムの処理状態。</param>
	/// <returns>表示状態。</returns>
	public static Visibility FailedToVisibility(BulkRegenerationStatus status) {
		return status == BulkRegenerationStatus.Failed ? Visibility.Visible : Visibility.Collapsed;
	}

	/// <summary>
	/// 処理状態がスキップの場合に <see cref="Visibility.Visible"/> を返します。
	/// </summary>
	/// <param name="status">アイテムの処理状態。</param>
	/// <returns>表示状態。</returns>
	public static Visibility SkippedToVisibility(BulkRegenerationStatus status) {
		return status == BulkRegenerationStatus.Skipped ? Visibility.Visible : Visibility.Collapsed;
	}

	/// <summary>
	/// 処理状態が処理中であるかどうかを返します。
	/// </summary>
	/// <param name="status">アイテムの処理状態。</param>
	/// <returns>処理中の場合は <see langword="true"/>。</returns>
	public static bool IsProcessing(BulkRegenerationStatus status) {
		return status == BulkRegenerationStatus.Processing;
	}

	/// <summary>
	/// 全体の実行状態が準備完了の場合に <see cref="Visibility.Visible"/> を返します。
	/// </summary>
	/// <param name="state">全体の実行状態。</param>
	/// <returns>表示状態。</returns>
	public static Visibility RunStateReadyToVisibility(BulkRegenerationRunState state) {
		return state == BulkRegenerationRunState.Ready ? Visibility.Visible : Visibility.Collapsed;
	}

	/// <summary>
	/// 全体の実行状態が実行中（順番待ちを含む）の場合に <see cref="Visibility.Visible"/> を返します。
	/// </summary>
	/// <param name="state">全体の実行状態。</param>
	/// <returns>表示状態。</returns>
	public static Visibility RunStateRunningToVisibility(BulkRegenerationRunState state) {
		return state is BulkRegenerationRunState.Waiting or BulkRegenerationRunState.Running ? Visibility.Visible : Visibility.Collapsed;
	}

	/// <summary>
	/// 全体の実行状態が完了の場合に <see cref="Visibility.Visible"/> を返します。
	/// </summary>
	/// <param name="state">全体の実行状態。</param>
	/// <returns>表示状態。</returns>
	public static Visibility RunStateCompletedToVisibility(BulkRegenerationRunState state) {
		return state == BulkRegenerationRunState.Completed ? Visibility.Visible : Visibility.Collapsed;
	}

	/// <summary>
	/// 全体の実行状態がエラー含み完了の場合に <see cref="Visibility.Visible"/> を返します。
	/// </summary>
	/// <param name="state">全体の実行状態。</param>
	/// <returns>表示状態。</returns>
	public static Visibility RunStateErrorToVisibility(BulkRegenerationRunState state) {
		return state == BulkRegenerationRunState.CompletedWithErrors ? Visibility.Visible : Visibility.Collapsed;
	}

	/// <summary>
	/// 全体の実行状態が中断の場合に <see cref="Visibility.Visible"/> を返します。
	/// </summary>
	/// <param name="state">全体の実行状態。</param>
	/// <returns>表示状態。</returns>
	public static Visibility RunStateCanceledToVisibility(BulkRegenerationRunState state) {
		return state == BulkRegenerationRunState.Canceled ? Visibility.Visible : Visibility.Collapsed;
	}

	/// <summary>
	/// 真偽値が <see langword="true"/> の場合に <see cref="Visibility.Visible"/> を返します。
	/// </summary>
	/// <param name="value">真偽値。</param>
	/// <returns>表示状態。</returns>
	public static Visibility BoolToVisibility(bool value) {
		return value ? Visibility.Visible : Visibility.Collapsed;
	}

	/// <summary>
	/// 文字列が <see langword="null"/> および空文字でない場合に <see cref="Visibility.Visible"/> を返します。
	/// </summary>
	/// <remarks>
	/// <c>x:Bind</c> の関数は、引数の値が <see langword="null"/> だと呼ばれず、表示が前のまま（初めは表示）になる。
	/// 渡す値は、無いことを <see langword="null"/> ではなく空文字で表すこと。
	/// </remarks>
	/// <param name="value">文字列。</param>
	/// <returns>表示状態。</returns>
	public static Visibility StringNotEmptyToVisibility(string? value) {
		return string.IsNullOrEmpty(value) ? Visibility.Collapsed : Visibility.Visible;
	}
}