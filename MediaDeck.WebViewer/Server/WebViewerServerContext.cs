using MediaDeck.WebViewer.Localization;
using MediaDeck.WebViewer.Media;
using MediaDeck.WebViewer.Security;
using MediaDeck.WebViewer.Services;
using Microsoft.Extensions.Logging;

namespace MediaDeck.WebViewer.Server;

/// <summary>
/// Web サーバーの各エンドポイントが使う、アプリ本体側のサービスと設定をまとめたもの
/// </summary>
/// <param name="AccessControl">アクセス制御</param>
/// <param name="ActivityMonitor">閲覧している間、PC をスリープさせないための監視</param>
/// <param name="DeviceTracker">閲覧した端末の記録</param>
/// <param name="Repository">メディアアイテムのリポジトリ</param>
/// <param name="Suggestions">検索欄の候補とフォルダーの一覧のリポジトリ</param>
/// <param name="Library">絞り込みに使うタグ・アルバム・フィルターの一覧のリポジトリ</param>
/// <param name="SortCatalog">画面で選べる並べ替えの条件</param>
/// <param name="ImageConverter">ブラウザ向けの画像変換</param>
/// <param name="PageReader">ページをめくって読むファイルの読み出し</param>
/// <param name="VideoTranscoder">ブラウザ向けの動画の変換（HLS）</param>
/// <param name="ResumePositions">動画の続きから再生する位置（アプリ本体のプレイヤーと共有する）</param>
/// <param name="ViewHistory">ファイルを開いた履歴を記録するサービス（アプリ本体と共有する）</param>
/// <param name="FilePathService">サムネイルのパスの解決に使うサービス</param>
/// <param name="Strings">画面で使う文言（ブラウザーの言語ごと）</param>
/// <param name="LoggerFactory">アプリ本体のロガーファクトリー</param>
internal sealed record WebViewerServerContext(
	WebViewerAccessControl AccessControl,
	WebViewerActivityMonitor ActivityMonitor,
	WebViewerDeviceTracker DeviceTracker,
	WebViewerMediaRepository Repository,
	WebViewerSuggestionRepository Suggestions,
	WebViewerLibraryRepository Library,
	WebViewerSortCatalog SortCatalog,
	BrowserImageConverter ImageConverter,
	WebViewerPageReader PageReader,
	HlsTranscoder VideoTranscoder,
	IVideoResumePositionService ResumePositions,
	IMediaViewHistoryService ViewHistory,
	IFilePathService FilePathService,
	WebViewerLocalizedStrings Strings,
	ILoggerFactory LoggerFactory);