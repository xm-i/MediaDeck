using MediaDeck.Composition.Interfaces.MediaItemTypes;
using MediaDeck.Core.Models.FolderManager;
using MediaDeck.Core.Services.BackgroundWorkers;

namespace MediaDeck.Core.Models.Files;

/// <summary>
/// アプリの外からドロップされたファイル・フォルダを登録するクラス。
/// 登録済みフォルダの中にあるものはそのまま登録し、外にあるものはフォルダごとライブラリへ追加してスキャンします（追加の確認は呼び出し側で行う）。
/// </summary>
[Inject(InjectServiceLifetime.Transient)]
public class ExternalDropRegistrar {
	private readonly FolderManagerModel _folderManager;
	private readonly FileRegistrar _fileRegistrar;
	private readonly IMediaItemTypeService _mediaItemTypeService;

	/// <summary>
	/// <see cref="ExternalDropRegistrar"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="folderManager">登録フォルダの管理。</param>
	/// <param name="fileRegistrar">ファイル登録処理。</param>
	/// <param name="mediaItemTypeService">メディアアイテムタイプサービス。</param>
	public ExternalDropRegistrar(FolderManagerModel folderManager, FileRegistrar fileRegistrar, IMediaItemTypeService mediaItemTypeService) {
		this._folderManager = folderManager;
		this._fileRegistrar = fileRegistrar;
		this._mediaItemTypeService = mediaItemTypeService;
	}

	/// <summary>
	/// ドロップされたパスを、登録済みフォルダの中にあるものと、ライブラリへ追加が必要なフォルダに分けます。
	/// </summary>
	/// <param name="droppedPaths">ドロップされたファイル・フォルダのパス。</param>
	/// <returns>分けた結果。</returns>
	public DroppedPathPlan CreatePlan(IEnumerable<string> droppedPaths) {
		return CreatePlan(
			droppedPaths,
			this._folderManager.Folders.Select(x => x.FolderPath).ToArray(),
			Directory.Exists);
	}

	/// <summary>
	/// 登録済みフォルダの中にあるファイル・フォルダを登録キューへ入れます。フォルダは配下の対象ファイルをすべて入れます。
	/// </summary>
	/// <param name="paths">登録済みフォルダの中にあるパス。</param>
	/// <returns>登録キューへ入れたファイルの数。</returns>
	public async Task<int> RegisterAsync(IReadOnlyList<string> paths) {
		var scope = new FolderScanScope(this._folderManager.Folders);
		var files = await Task.Run(() => paths
			.SelectMany(x => this.EnumerateTargetFiles(x, scope))
			.Distinct(StringComparer.OrdinalIgnoreCase)
			.ToList()).ConfigureAwait(false);
		if (files.Count > 0) {
			// 利用者がいま落としたものなので、一括スキャンより先に登録する
			this._fileRegistrar.EnqueueRange(files, BackgroundItemPriority.Interactive);
		}
		return files.Count;
	}

	/// <summary>
	/// フォルダをライブラリへ追加し、スキャンします。登録済みのフォルダは追加せずに飛ばします。
	/// </summary>
	/// <param name="folders">追加するフォルダのパス。</param>
	/// <returns>タスク。</returns>
	public async Task AddFoldersAndScanAsync(IReadOnlyList<string> folders) {
		foreach (var folder in folders) {
			if (!this._folderManager.AddFolder(folder)) {
				continue;
			}
			var added = this._folderManager.Folders.LastOrDefault(x => string.Equals(x.FolderPath, folder, StringComparison.OrdinalIgnoreCase));
			if (added != null) {
				await this._folderManager.ScanFolder(added);
			}
		}
	}

	/// <summary>
	/// パスがファイルなら対象のときだけそのファイルを、フォルダなら配下の対象ファイルを列挙します。
	/// 登録フォルダの設定で対象から外したサブフォルダの中は除きます。ただし、外したファイルやフォルダそのものを落とした場合は、利用者の指示を優先して登録します。
	/// </summary>
	private IEnumerable<string> EnumerateTargetFiles(string path, FolderScanScope scope) {
		if (File.Exists(path)) {
			if (this._mediaItemTypeService.IsTargetPath(path)) {
				return [path];
			}
			return [];
		}
		if (!Directory.Exists(path)) {
			return [];
		}
		var options = new EnumerationOptions {
			IgnoreInaccessible = true,
			RecurseSubdirectories = true,
		};
		var files = Directory.EnumerateFiles(path, "*", options).Where(x => this._mediaItemTypeService.IsTargetPath(x));
		return scope.IsExcludedDirectory(path) ? files : files.Where(x => !scope.IsExcludedFile(x));
	}

	/// <summary>
	/// ドロップされたパスを、登録済みフォルダの中にあるものと、追加が必要なフォルダに分けます。
	/// </summary>
	/// <param name="droppedPaths">ドロップされたファイル・フォルダのパス。</param>
	/// <param name="registeredFolders">登録済みフォルダのパス。</param>
	/// <param name="isDirectory">パスがフォルダかどうかを判定する関数。</param>
	/// <returns>分けた結果。</returns>
	public static DroppedPathPlan CreatePlan(IEnumerable<string> droppedPaths, IReadOnlyList<string> registeredFolders, Func<string, bool> isDirectory) {
		var roots = registeredFolders.Select(NormalizePath).ToArray();
		var inside = new List<string>();
		var foldersToAdd = new List<string>();
		foreach (var path in droppedPaths.Select(NormalizePath).Distinct(StringComparer.OrdinalIgnoreCase)) {
			if (roots.Any(root => IsSameOrUnder(path, root))) {
				inside.Add(path);
				continue;
			}
			var folder = isDirectory(path) ? path : Path.GetDirectoryName(path);
			if (!string.IsNullOrEmpty(folder) && !foldersToAdd.Contains(folder, StringComparer.OrdinalIgnoreCase)) {
				foldersToAdd.Add(folder);
			}
		}
		// 親フォルダも追加するなら、その中のフォルダは別に追加しない
		var outermost = foldersToAdd
			.Where(folder => !foldersToAdd.Any(other => !string.Equals(other, folder, StringComparison.OrdinalIgnoreCase) && IsSameOrUnder(folder, other)))
			.ToList();
		return new(inside, outermost);
	}

	/// <summary>
	/// パスがフォルダと同じか、その配下にあるかを判定します。
	/// </summary>
	private static bool IsSameOrUnder(string path, string folder) {
		if (string.Equals(path, folder, StringComparison.OrdinalIgnoreCase)) {
			return true;
		}
		var prefix = folder.EndsWith(Path.DirectorySeparatorChar) || folder.EndsWith(Path.AltDirectorySeparatorChar)
			? folder
			: folder + Path.DirectorySeparatorChar;
		return path.StartsWith(prefix, StringComparison.OrdinalIgnoreCase);
	}

	/// <summary>
	/// 比較用にパスを正規化します（絶対パス化と末尾の区切り文字の除去）。
	/// </summary>
	private static string NormalizePath(string path) {
		try {
			return Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));
		} catch (Exception) {
			return path;
		}
	}
}