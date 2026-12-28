using GenJsonConfig.Attributes;

namespace MediaDeck.Composition.Stores.Config.Model.Objects;

[Inject(InjectServiceLifetime.Transient)]
[GenerateJsonConfigDto]
public class FolderModel() {
	public string FolderPath {
		get;
		set;
	} = string.Empty;

	public bool IsGroupingRoot {
		get;
		set;
	}

	/// <summary>
	/// 起動時にこのフォルダーを自動でスキャンするかどうか
	/// </summary>
	public bool ScanOnStartup {
		get;
		set;
	}

	/// <summary>
	/// サブフォルダーの中もスキャンするかどうか。この項目がない以前の設定ファイルでは、既定値の <c>true</c> になる
	/// </summary>
	public bool IncludeSubfolders {
		get;
		set;
	} = true;

	/// <summary>
	/// サブフォルダーの中もスキャンする場合に、除外するフォルダーのパス（その中も含めて除外する）
	/// </summary>
	public ObservableList<string> ExcludedFolders {
		get;
	} = [];

	[ExcludeProperty]
	public ReactiveProperty<bool> IsScanning {
		get;
	} = new(false);

	[ExcludeProperty]
	public ReactiveProperty<long> TotalCount {
		get;
	} = new(0);

	[ExcludeProperty]
	public ReactiveProperty<long> RemainingCount {
		get;
	} = new(0);
}