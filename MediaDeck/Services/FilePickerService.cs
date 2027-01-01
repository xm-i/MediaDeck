using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading.Tasks;

using MediaDeck.Composition.Interfaces.Services;
using MediaDeck.Composition.Objects;

using Microsoft.Extensions.Logging;

using Windows.Storage.Pickers;

using WinRT.Interop;

namespace MediaDeck.Services;

/// <summary>
/// WinUI 3 の <see cref="FileOpenPicker"/> および <see cref="FolderPicker"/> を用いて
/// <see cref="IFilePickerService"/> を実装するサービス。
/// </summary>
[Inject(InjectServiceLifetime.Singleton, typeof(IFilePickerService))]
public partial class FilePickerService(ILogger<FilePickerService> logger) : IFilePickerService {
	private readonly ILogger<FilePickerService> _logger = logger;

	[LibraryImport("user32.dll")]
	private static partial nint GetActiveWindow();

	private static nint ResolveWindowHandle(object? parentWindow) {
		if (parentWindow is Microsoft.UI.Xaml.Window window) {
			return WindowNative.GetWindowHandle(window);
		}
		return GetActiveWindow();
	}

	/// <inheritdoc />
	public async Task<PickedImage?> PickImageAsync() {
		var hWnd = ResolveWindowHandle(null);

		var picker = new FileOpenPicker {
			ViewMode = PickerViewMode.Thumbnail,
			SuggestedStartLocation = PickerLocationId.PicturesLibrary,
		};
		picker.FileTypeFilter.Add(".png");
		picker.FileTypeFilter.Add(".jpg");
		picker.FileTypeFilter.Add(".jpeg");
		picker.FileTypeFilter.Add(".bmp");
		picker.FileTypeFilter.Add(".gif");
		picker.FileTypeFilter.Add(".webp");

		if (hWnd != 0) {
			InitializeWithWindow.Initialize(picker, hWnd);
		}

		var file = await picker.PickSingleFileAsync();
		if (file is null) {
			return null;
		}
		try {
			return new PickedImage(file.Name, await File.ReadAllBytesAsync(file.Path));
		} catch (Exception ex) {
			// null を返すとキャンセルと区別できず、利用者には無反応に見えるため、ログに残して呼び出し元へ送出する
			this._logger.LogWarning(ex, "Failed to read picked image at {Path}", file.Path);
			throw;
		}
	}

	/// <inheritdoc />
	public async Task<string?> PickFolderAsync(object? parentWindow = null) {
		var hWnd = ResolveWindowHandle(parentWindow);

		var picker = new FolderPicker {
			SuggestedStartLocation = PickerLocationId.Desktop,
		};
		picker.FileTypeFilter.Add("*");

		if (hWnd != 0) {
			InitializeWithWindow.Initialize(picker, hWnd);
		}

		try {
			var folder = await picker.PickSingleFolderAsync();
			return folder?.Path;
		} catch (Exception ex) {
			// null を返すとキャンセルと区別できず、利用者には無反応に見えるため、ログに残して呼び出し元へ送出する
			this._logger.LogWarning(ex, "Failed to pick folder");
			throw;
		}
	}

	/// <inheritdoc />
	public async Task<IReadOnlyList<string>> PickFoldersAsync(string initialFolder, object? parentWindow = null) {
		try {
			// Windows.Storage.Pickers では複数のフォルダを選べず、開くフォルダも指定できないため、Windows App SDK のものを使う
			var windowId = Microsoft.UI.Win32Interop.GetWindowIdFromWindow(ResolveWindowHandle(parentWindow));
			var picker = new Microsoft.Windows.Storage.Pickers.FolderPicker(windowId);
			if (Directory.Exists(initialFolder)) {
				picker.SuggestedFolder = initialFolder;
			}
			var folders = await picker.PickMultipleFoldersAsync();
			return folders.Select(x => x.Path).ToArray();
		} catch (Exception ex) {
			// 空を返すとキャンセルと区別できず、利用者には無反応に見えるため、ログに残して呼び出し元へ送出する
			this._logger.LogWarning(ex, "Failed to pick folders");
			throw;
		}
	}

	/// <inheritdoc />
	public async Task<string?> PickFileAsync(IReadOnlyList<string> fileTypes, object? parentWindow = null) {
		var hWnd = ResolveWindowHandle(parentWindow);

		var picker = new FileOpenPicker {
			ViewMode = PickerViewMode.List,
			SuggestedStartLocation = PickerLocationId.DocumentsLibrary,
		};
		foreach (var fileType in fileTypes) {
			picker.FileTypeFilter.Add(fileType);
		}

		if (hWnd != 0) {
			InitializeWithWindow.Initialize(picker, hWnd);
		}

		try {
			var file = await picker.PickSingleFileAsync();
			return file?.Path;
		} catch (Exception ex) {
			// null を返すとキャンセルと区別できず、利用者には無反応に見えるため、ログに残して呼び出し元へ送出する
			this._logger.LogWarning(ex, "Failed to pick file");
			throw;
		}
	}
}