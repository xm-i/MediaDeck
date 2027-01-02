using MediaDeck.Composition.Interfaces.MediaItemTypes.Models;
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
	/// 中身がクラウドにしかないかどうかの変化がデータベースへ反映された際の通知ストリーム。変わったファイルの ID と、クラウドにしかないかどうかを渡す
	/// </summary>
	public static Subject<IReadOnlyDictionary<long, bool>> CloudOnlyStatesChanged {
		get;
	} = new();

	/// <summary>
	/// 一括再解析のまとまりが終わった際の通知ストリーム
	/// </summary>
	public static Subject<Unit> ReanalysisBatchCompleted {
		get;
	} = new();

	/// <summary>
	/// 複数ファイルの評価変更がモデルへ反映された際の通知ストリーム
	/// </summary>
	public static Subject<IReadOnlyCollection<IMediaItemModel>> RatesUpdated {
		get;
	} = new();

	/// <summary>
	/// 複数ファイルのお気に入りの変更がモデルへ反映された際の通知ストリーム
	/// </summary>
	public static Subject<IReadOnlyCollection<IMediaItemModel>> FavoritesUpdated {
		get;
	} = new();

	/// <summary>
	/// ファイルの説明文の変更がデータベースへ反映された際の通知ストリーム
	/// </summary>
	public static Subject<Unit> DescriptionUpdated {
		get;
	} = new();

	/// <summary>
	/// ファイルに入れたカスタムプロパティの値がデータベースへ反映された際の通知ストリーム。変えたファイルの ID と、新しい値すべてを渡す
	/// </summary>
	public static Subject<IReadOnlyDictionary<long, CustomPropertyValueSet>> CustomPropertiesUpdated {
		get;
	} = new();

	/// <summary>
	/// ファイルに書かれた評価とキーワードの取り込みがデータベースへ反映された際の通知ストリーム
	/// </summary>
	public static Subject<ImportedAnnotations> AnnotationsImported {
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

	/// <summary>
	/// 位置情報や住所の情報がデータベースへ反映された際の通知ストリーム
	/// </summary>
	public static Subject<Unit> PositionsUpdated {
		get;
	} = new();
}