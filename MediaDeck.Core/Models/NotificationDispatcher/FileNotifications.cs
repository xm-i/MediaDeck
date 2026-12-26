using MediaDeck.Composition.Objects;
using MediaDeck.Composition.Tables;

namespace MediaDeck.Core.Models.NotificationDispatcher;

/// <summary>
/// ファイルの登録および変更に関する通知を提供します。
/// </summary>
public static class FileNotifications {
	/// <summary>
	/// ファイルが新規登録された際の通知ストリーム
	/// </summary>
	public static Subject<MediaItem> FileRegistered {
		get;
	} = new();

	/// <summary>
	/// ファイル変更同期（移動・リネーム・削除など）がデータベースへ反映された際の通知ストリーム
	/// </summary>
	public static Subject<Unit> FilesChanged {
		get;
	} = new();

	/// <summary>
	/// ファイルの再解析がデータベースへ反映された際の通知ストリーム
	/// </summary>
	public static Subject<MediaItem> FileReanalyzed {
		get;
	} = new();

	/// <summary>
	/// バックグラウンドで作り直したサムネイルがデータベースへ反映された際の通知ストリーム
	/// </summary>
	public static Subject<MediaItemThumbnail> ThumbnailRegenerated {
		get;
	} = new();

	/// <summary>
	/// ファイルを開いたことが閲覧履歴に保存された際の通知ストリーム
	/// </summary>
	public static Subject<Unit> ViewHistoryRecorded {
		get;
	} = new();

	/// <summary>
	/// すべての閲覧履歴が消去された際の通知ストリーム
	/// </summary>
	public static Subject<Unit> ViewHistoryCleared {
		get;
	} = new();
}