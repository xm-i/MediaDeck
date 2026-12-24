using System.Collections.ObjectModel;
using MediaDeck.Core.Models.Files;

namespace MediaDeck.ViewModels.Dialogs;

/// <summary>
/// ファイルの移動先を選ぶフォルダツリーのノード。子フォルダは開いたときに読み込みます。
/// </summary>
public sealed class MoveDestinationFolderNode {
	private readonly Func<string, IReadOnlyList<string>> _getChildFolders;
	private readonly Func<string, bool> _hasChildFolders;
	private bool _isLoaded;

	/// <summary>
	/// <see cref="MoveDestinationFolderNode"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="folderPath">フォルダのフルパス。</param>
	/// <param name="name">表示名。</param>
	/// <param name="getChildFolders">子フォルダのフルパス一覧を取得する関数。</param>
	/// <param name="hasChildFolders">子フォルダがあるかどうかを判定する関数。</param>
	public MoveDestinationFolderNode(string folderPath, string name, Func<string, IReadOnlyList<string>> getChildFolders, Func<string, bool> hasChildFolders) {
		this.FolderPath = folderPath;
		this.Name = name;
		this._getChildFolders = getChildFolders;
		this._hasChildFolders = hasChildFolders;
		this.HasUnrealizedChildren = hasChildFolders(folderPath);
	}

	/// <summary>
	/// フォルダのフルパスを取得します。
	/// </summary>
	public string FolderPath {
		get;
	}

	/// <summary>
	/// 表示名を取得します。
	/// </summary>
	public string Name {
		get;
	}

	/// <summary>
	/// 読み込んだ子フォルダを取得します。
	/// </summary>
	public ObservableCollection<MoveDestinationFolderNode> Children {
		get;
	} = [];

	/// <summary>
	/// まだ読み込んでいない子フォルダがあるかどうかを取得します。
	/// </summary>
	public bool HasUnrealizedChildren {
		get;
		private set;
	}

	/// <summary>
	/// 子フォルダを読み込みます。読み込み済みの場合は何もしません。
	/// </summary>
	public void LoadChildren() {
		if (this._isLoaded) {
			return;
		}
		this._isLoaded = true;
		foreach (var child in this._getChildFolders(this.FolderPath)) {
			this.Children.Add(new MoveDestinationFolderNode(child, Path.GetFileName(child), this._getChildFolders, this._hasChildFolders));
		}
		this.HasUnrealizedChildren = false;
	}

	/// <summary>
	/// 登録済みフォルダをルートとするノードを作ります。ルートはフルパスで表示します。
	/// </summary>
	/// <param name="registeredFolders">登録済みフォルダのパス一覧。</param>
	/// <returns>ルートノード一覧。</returns>
	public static IReadOnlyList<MoveDestinationFolderNode> CreateRoots(IEnumerable<string> registeredFolders) {
		return CreateRoots(registeredFolders, FileRelocator.GetChildFolders, FileRelocator.HasChildFolders);
	}

	/// <summary>
	/// 登録済みフォルダをルートとするノードを作ります。ほかの登録済みフォルダの中にあるフォルダは、そのフォルダの中に出るためルートにしません。
	/// </summary>
	/// <param name="registeredFolders">登録済みフォルダのパス一覧。</param>
	/// <param name="getChildFolders">子フォルダのフルパス一覧を取得する関数。</param>
	/// <param name="hasChildFolders">子フォルダがあるかどうかを判定する関数。</param>
	/// <returns>ルートノード一覧。</returns>
	public static IReadOnlyList<MoveDestinationFolderNode> CreateRoots(IEnumerable<string> registeredFolders, Func<string, IReadOnlyList<string>> getChildFolders, Func<string, bool> hasChildFolders) {
		var folders = registeredFolders
			.Where(x => !string.IsNullOrWhiteSpace(x))
			.Select(x => Path.TrimEndingDirectorySeparator(x))
			.Distinct(StringComparer.OrdinalIgnoreCase)
			.ToArray();
		return folders
			.Where(folder => !folders.Any(other => !string.Equals(other, folder, StringComparison.OrdinalIgnoreCase) && FileRelocator.IsInsideRegisteredFolders(folder, [other])))
			.Order(StringComparer.CurrentCultureIgnoreCase)
			.Select(folder => new MoveDestinationFolderNode(folder, folder, getChildFolders, hasChildFolders))
			.ToArray();
	}
}