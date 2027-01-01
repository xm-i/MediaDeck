using MediaDeck.Composition.Objects;

namespace MediaDeck.Composition.Interfaces.Services;

/// <summary>
/// ファイル選択ダイアログを提供するサービスインターフェース。
/// WinUI 等の UI 実装詳細を ViewModel から隠蔽する。
/// </summary>
public interface IFilePickerService {
	/// <summary>
	/// 画像ファイルを選択するダイアログを表示し、選択されたファイルの名前と中身を返す。
	/// </summary>
	/// <returns>選択された画像。ユーザーがキャンセルした場合は <c>null</c>。</returns>
	/// <exception cref="Exception">選択したファイルを読み込めなかった場合。</exception>
	public Task<PickedImage?> PickImageAsync();

	/// <summary>
	/// フォルダを選択するダイアログを表示し、選択されたフォルダのパスを返す。
	/// </summary>
	/// <param name="parentWindow">親ウィンドウ（省略可能）。</param>
	/// <returns>選択されたフォルダの絶対パス。ユーザーがキャンセルした場合は <c>null</c>。</returns>
	/// <exception cref="Exception">フォルダ選択ダイアログを表示できなかった場合。</exception>
	public Task<string?> PickFolderAsync(object? parentWindow = null);

	/// <summary>
	/// 複数のフォルダを選択できるダイアログを表示し、選択されたフォルダのパスを返す。
	/// </summary>
	/// <param name="initialFolder">最初に開くフォルダのパス。存在しない場合は無視する。</param>
	/// <param name="parentWindow">親ウィンドウ（省略可能）。</param>
	/// <returns>選択されたフォルダの絶対パス。ユーザーがキャンセルした場合は空。</returns>
	/// <exception cref="Exception">フォルダ選択ダイアログを表示できなかった場合。</exception>
	public Task<IReadOnlyList<string>> PickFoldersAsync(string initialFolder, object? parentWindow = null);

	/// <summary>
	/// 指定した種類のファイルを選択するダイアログを表示し、選択されたファイルのパスを返す。
	/// </summary>
	/// <param name="fileTypes">選択できるファイルの拡張子（例: <c>.pfx</c>）</param>
	/// <param name="parentWindow">親ウィンドウ（省略可能）。</param>
	/// <returns>選択されたファイルの絶対パス。ユーザーがキャンセルした場合は <c>null</c>。</returns>
	/// <exception cref="Exception">ファイル選択ダイアログを表示できなかった場合。</exception>
	public Task<string?> PickFileAsync(IReadOnlyList<string> fileTypes, object? parentWindow = null);
}