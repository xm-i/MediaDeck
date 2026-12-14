using MediaDeck.Common.Base;

namespace MediaDeck.Composition.Interfaces.Services;

/// <summary>
/// クリップボード操作を提供するサービスインターフェース。
/// WinUI 等の UI / OS 実装詳細を ViewModel から隠蔽します。
/// </summary>
public interface IClipboardService : IServiceBase {
	/// <summary>
	/// 指定されたテキストをクリップボードに設定します。
	/// </summary>
	/// <param name="text">クリップボードにコピーするテキスト。</param>
	public void SetText(string text);

	/// <summary>
	/// 指定された画像ファイルを、画像（ビットマップ）としてクリップボードに設定します。
	/// チャットや画像編集ソフトへそのまま貼り付けられます。
	/// </summary>
	/// <param name="filePath">コピーする画像ファイルのフルパス。</param>
	/// <returns>非同期タスク。</returns>
	public Task SetImageAsync(string filePath);

	/// <summary>
	/// 指定されたファイル・フォルダを、エクスプローラーへ貼り付けられる形式でクリップボードに設定します。
	/// 存在しないパスは含めません。
	/// </summary>
	/// <param name="paths">コピーするファイル・フォルダのフルパス一覧。</param>
	/// <returns>非同期タスク。</returns>
	public Task SetFilesAsync(IReadOnlyList<string> paths);
}