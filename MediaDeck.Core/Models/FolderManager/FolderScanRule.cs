using System.IO.Enumeration;

using MediaDeck.Composition.Stores.Config.Model.Objects;
using MediaDeck.Core.Services.FileChangeMonitor;

namespace MediaDeck.Core.Models.FolderManager;

/// <summary>
/// 1 つの登録フォルダーについて、どのサブフォルダーまでをスキャンの対象にするかを判定するクラス。
/// 作った時点の設定を使うため、判定している間に設定が変わっても結果は混ざりません。
/// </summary>
internal sealed class FolderScanRule {
	private readonly string _folderPath;
	private readonly string _normalizedRoot;
	private readonly bool _includeSubfolders;
	private readonly HashSet<string> _excludedFolders;

	/// <summary>
	/// <see cref="FolderScanRule"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="folder">登録フォルダー</param>
	public FolderScanRule(FolderModel folder) {
		this._folderPath = folder.FolderPath;
		this._normalizedRoot = FileChangePathUtility.NormalizePath(folder.FolderPath);
		this._includeSubfolders = folder.IncludeSubfolders;
		this._excludedFolders = folder.ExcludedFolders
			.Select(FileChangePathUtility.NormalizePath)
			.Where(x => !string.IsNullOrEmpty(x))
			.ToHashSet(StringComparer.OrdinalIgnoreCase);
	}

	/// <summary>
	/// 対象にしないサブフォルダーがあるかどうかを取得します。
	/// </summary>
	public bool HasRestriction {
		get {
			return !this._includeSubfolders || this._excludedFolders.Count > 0;
		}
	}

	/// <summary>
	/// フォルダーが、登録フォルダーと同じか、その中にあるかを判定します。対象かどうかは問いません。
	/// </summary>
	/// <param name="directoryPath">判定するフォルダーのパス</param>
	/// <returns>登録フォルダーと同じか、その中にある場合は <c>true</c></returns>
	public bool Contains(string directoryPath) {
		return FileChangePathUtility.IsSelfOrDescendant(directoryPath, this._normalizedRoot);
	}

	/// <summary>
	/// フォルダーの直下のファイルが、スキャンの対象になるかを判定します。
	/// </summary>
	/// <param name="directoryPath">判定するフォルダーのパス</param>
	/// <returns>対象になる場合は <c>true</c></returns>
	public bool IsTargetDirectory(string directoryPath) {
		if (!this.Contains(directoryPath)) {
			return false;
		}
		if (string.Equals(FileChangePathUtility.NormalizePath(directoryPath), this._normalizedRoot, StringComparison.OrdinalIgnoreCase)) {
			return true;
		}
		return this._includeSubfolders && !FileChangePathUtility.IsSelfOrDescendantOfAny(directoryPath, this._excludedFolders);
	}

	/// <summary>
	/// 登録フォルダーの中の、対象のファイルを列挙します。対象にしないサブフォルダーの中は調べません。
	/// </summary>
	/// <returns>ファイルのパス</returns>
	public IEnumerable<string> EnumerateFiles() {
		var options = new EnumerationOptions {
			IgnoreInaccessible = true,
			RecurseSubdirectories = this._includeSubfolders,
		};
		return new FileSystemEnumerable<string>(this._folderPath, (ref FileSystemEntry entry) => entry.ToSpecifiedFullPath(), options) {
			ShouldIncludePredicate = (ref FileSystemEntry entry) => !entry.IsDirectory,
			ShouldRecursePredicate = (ref FileSystemEntry entry) => this._excludedFolders.Count == 0 || this.IsTargetDirectory(entry.ToSpecifiedFullPath()),
		};
	}

	/// <summary>
	/// 登録フォルダーのすぐ下にある、対象のサブフォルダーを列挙します。
	/// </summary>
	/// <returns>サブフォルダーのパス</returns>
	public IEnumerable<string> EnumerateSubfolders() {
		if (!this._includeSubfolders) {
			return [];
		}
		var options = new EnumerationOptions {
			IgnoreInaccessible = true,
			RecurseSubdirectories = false,
		};
		return Directory.EnumerateDirectories(this._folderPath, "*", options).Where(this.IsTargetDirectory);
	}
}