using MediaDeck.Composition.Stores.Config.Model.Objects;

namespace MediaDeck.Core.Models.FolderManager;

/// <summary>
/// すべての登録フォルダーの設定から、パスがスキャンの対象から外されているかを判定するクラス。
/// </summary>
/// <remarks>
/// 登録フォルダーは入れ子にできるため、親の設定で外したフォルダーでも、それ自体が登録されていれば対象になります。
/// </remarks>
internal sealed class FolderScanScope {
	private readonly FolderScanRule[] _rules;
	private readonly bool _hasRestriction;

	/// <summary>
	/// <see cref="FolderScanScope"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="folders">登録フォルダー</param>
	public FolderScanScope(IEnumerable<FolderModel> folders) {
		this._rules = [.. folders.Select(x => new FolderScanRule(x))];
		this._hasRestriction = this._rules.Any(x => x.HasRestriction);
	}

	/// <summary>
	/// フォルダーの直下のファイルが、登録フォルダーの設定で対象から外されているかを判定します。
	/// どの登録フォルダーの中にもない場合は、外されているとはみなしません。
	/// </summary>
	/// <param name="directoryPath">判定するフォルダーのパス</param>
	/// <returns>外されている場合は <c>true</c></returns>
	public bool IsExcludedDirectory(string directoryPath) {
		return this._hasRestriction
			&& this._rules.Any(x => x.Contains(directoryPath))
			&& !this._rules.Any(x => x.IsTargetDirectory(directoryPath));
	}

	/// <summary>
	/// ファイルが、登録フォルダーの設定で対象から外されているかを判定します。
	/// </summary>
	/// <param name="filePath">判定するファイルのパス</param>
	/// <returns>外されている場合は <c>true</c></returns>
	public bool IsExcludedFile(string filePath) {
		return this._hasRestriction
			&& Path.GetDirectoryName(filePath) is { Length: > 0 } directoryPath
			&& this.IsExcludedDirectory(directoryPath);
	}
}