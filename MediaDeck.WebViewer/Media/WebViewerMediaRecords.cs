using System.ComponentModel;
using System.Linq.Expressions;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Tables;

namespace MediaDeck.WebViewer.Media;

/// <summary>
/// Web ビューアの一覧・検索の条件
/// </summary>
/// <param name="Keyword">キーワード（空白区切りで AND 検索）。指定しない場合は <c>null</c></param>
/// <param name="MediaType">絞り込むメディアの種別。指定しない場合は <c>null</c></param>
/// <param name="Skip">読み飛ばす件数</param>
/// <param name="Take">取得する件数</param>
/// <param name="MaxMediaItemId">
/// 対象とするメディアアイテム ID の上限。追加読み込みの間に登録されたファイルで並びがずれないよう、1 ページ目で返した値を以降のページで指定する。
/// 1 ページ目は <c>null</c>
/// </param>
internal sealed record WebViewerSearchRequest(string? Keyword, MediaType? MediaType, int Skip, int Take, long? MaxMediaItemId) {
	/// <summary>
	/// 絞り込むタグの ID（すべてのタグが付いたものに絞り込む。子孫タグが付いたものも含める）
	/// </summary>
	public IReadOnlyList<int> TagIds {
		get;
		init;
	} = [];

	/// <summary>
	/// 絞り込むフォルダーのパス（サブフォルダーを含める）。指定しない場合は <c>null</c>
	/// </summary>
	public string? FolderPath {
		get;
		init;
	}

	/// <summary>
	/// 絞り込むアルバムのパス（サブアルバムを含める。スマートアルバムは保存した検索条件で探す）。指定しない場合は <c>null</c>
	/// </summary>
	public string? AlbumPath {
		get;
		init;
	}

	/// <summary>
	/// 評価の下限（この評価以上のものに絞り込む）。0 以下の場合は絞り込まない
	/// </summary>
	public int MinRate {
		get;
		init;
	}

	/// <summary>
	/// アプリ本体で保存したフィルターの条件式（すべてに一致するものに絞り込む）
	/// </summary>
	public IReadOnlyList<Expression<Func<MediaItem, bool>>> FilterConditions {
		get;
		init;
	} = [];

	/// <summary>
	/// 並べ替えの条件。空の場合は登録日時の新しい順
	/// </summary>
	public IReadOnlyList<WebViewerSortKey> Sort {
		get;
		init;
	} = [];

	/// <summary>
	/// 並べ替えを逆順にするかどうか
	/// </summary>
	public bool Reverse {
		get;
		init;
	}

	/// <summary>
	/// ランダムの並べ替えに使うシード値。ページをまたいで並びが変わらないよう、画面側で決めた値を毎回指定する
	/// </summary>
	public int Seed {
		get;
		init;
	} = 1;
}

/// <summary>
/// 並べ替えの条件の 1 つ
/// </summary>
/// <param name="Key">並べ替えのキー</param>
/// <param name="Direction">並べ替えの方向</param>
internal sealed record WebViewerSortKey(SortItemKey Key, ListSortDirection Direction);

/// <summary>
/// 画面で選べる並べ替えの条件（アプリ本体で定義したソート条件）
/// </summary>
/// <param name="Id">ソート条件の ID</param>
/// <param name="Name">表示名</param>
/// <param name="Keys">並べ替えのキーの一覧（優先する順）</param>
internal sealed record WebViewerSortOption(Guid Id, string Name, IReadOnlyList<WebViewerSortKey> Keys);

/// <summary>
/// 検索欄に出す候補の種別
/// </summary>
internal enum WebViewerSuggestionKind {
	/// <summary>
	/// タグ
	/// </summary>
	Tag,

	/// <summary>
	/// フォルダー
	/// </summary>
	Folder,
}

/// <summary>
/// 検索欄に出す候補
/// </summary>
/// <param name="Kind">候補の種別</param>
/// <param name="Value">絞り込みに使う値（タグ ID またはフォルダーのパス）</param>
/// <param name="Label">表示名（タグ名またはフォルダー名）</param>
/// <param name="Detail">補足（一致した別名またはフォルダーのパス）。ない場合は <c>null</c></param>
/// <param name="Count">対象のファイル数</param>
internal sealed record WebViewerSuggestion(WebViewerSuggestionKind Kind, string Value, string Label, string? Detail, int Count);

/// <summary>
/// 表示画面の「情報」に出す、メディアアイテムの詳しい情報
/// </summary>
/// <param name="FolderPath">ファイルがあるフォルダーのパス</param>
/// <param name="TakenTime">撮影日時。分からない場合は <c>null</c></param>
/// <param name="ModifiedTime">ファイルの更新日時</param>
/// <param name="Camera">カメラ（メーカーと機種）。分からない場合は <c>null</c></param>
/// <param name="Lens">レンズ。分からない場合は <c>null</c></param>
/// <param name="Rate">評価（1～5）。評価がない場合は 0</param>
/// <param name="Tags">タグ名の一覧（名前の順）</param>
internal sealed record WebViewerMediaInfo(
	string FolderPath,
	DateTime? TakenTime,
	DateTime ModifiedTime,
	string? Camera,
	string? Lens,
	int Rate,
	IReadOnlyList<string> Tags);

/// <summary>
/// データベースに保存した、動画の再生位置
/// </summary>
/// <param name="ResumeSeconds">再生をやめた位置（秒）。覚えていない場合は <c>null</c></param>
/// <param name="DurationSeconds">動画の長さ（秒）。分からない場合は <c>null</c></param>
internal sealed record WebViewerStoredPlayback(double? ResumeSeconds, double? DurationSeconds);

/// <summary>
/// タグの一覧の項目
/// </summary>
/// <param name="Id">タグ ID</param>
/// <param name="Name">タグ名</param>
/// <param name="ParentId">親タグの ID。親を持たない場合は <c>null</c></param>
/// <param name="Count">タグを付けたファイル数</param>
internal sealed record WebViewerTag(int Id, string Name, int? ParentId, int Count);

/// <summary>
/// フォルダーの一覧の項目
/// </summary>
/// <param name="Value">フォルダーのパス</param>
/// <param name="Label">表示名（親フォルダーからの相対パス。いちばん上のフォルダーはパスそのもの）</param>
/// <param name="Count">ファイル数（サブフォルダーを含む）</param>
/// <param name="HasChildren">サブフォルダーがあるかどうか</param>
internal sealed record WebViewerFolder(string Value, string Label, int Count, bool HasChildren);

/// <summary>
/// アプリ本体で保存したフィルターの一覧の項目
/// </summary>
/// <param name="Id">フィルターの ID</param>
/// <param name="Name">表示名</param>
internal sealed record WebViewerFilter(Guid Id, string Name);

/// <summary>
/// アルバムの一覧の項目
/// </summary>
/// <param name="Path">アルバムのパス（'/' 区切り）</param>
/// <param name="Count">アルバムに直接入れたファイル数</param>
/// <param name="IsSmart">保存した検索条件で探すスマートアルバムかどうか</param>
internal sealed record WebViewerAlbum(string Path, int Count, bool IsSmart);

/// <summary>
/// Web ビューアの一覧・検索の結果
/// </summary>
/// <param name="TotalCount">条件に一致する件数</param>
/// <param name="MaxMediaItemId">対象としたメディアアイテム ID の上限。次のページの取得で指定する</param>
/// <param name="Items">このページの項目</param>
internal sealed record WebViewerSearchResult(int TotalCount, long? MaxMediaItemId, IReadOnlyList<WebViewerMediaRecord> Items);

/// <summary>
/// Web ビューアで扱うメディアアイテムの情報
/// </summary>
/// <param name="Id">メディアアイテム ID</param>
/// <param name="MediaType">メディアの種別</param>
/// <param name="FilePath">ファイルのパス</param>
/// <param name="Width">幅（px）</param>
/// <param name="Height">高さ（px）</param>
/// <param name="FileSize">ファイルサイズ（バイト）</param>
/// <param name="Duration">動画の長さ（秒）。動画以外は <c>null</c></param>
/// <param name="ModifiedTime">ファイルの更新日時</param>
/// <param name="ThumbnailFileName">サムネイルの相対パス。未作成の場合は <c>null</c></param>
/// <param name="ThumbnailSize">サムネイルを作成したサイズ</param>
/// <param name="LargeThumbnailSize">大きいサムネイルを作成したサイズ。未作成の場合は <c>null</c></param>
internal sealed record WebViewerMediaRecord(
	long Id,
	MediaType MediaType,
	string FilePath,
	int Width,
	int Height,
	long FileSize,
	double? Duration,
	DateTime ModifiedTime,
	string? ThumbnailFileName,
	int ThumbnailSize,
	int? LargeThumbnailSize);