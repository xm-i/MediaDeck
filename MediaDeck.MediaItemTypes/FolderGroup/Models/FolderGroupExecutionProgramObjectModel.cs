using GenJsonConfig.Attributes;
using MediaDeck.Composition.Enum;
using MediaDeck.MediaItemTypes.Base.Models;

namespace MediaDeck.MediaItemTypes.FolderGroup.Models;

/// <summary>
/// フォルダグループの実行設定を保持するオブジェクト。
/// </summary>
[GenerateJsonConfigDto(IncludeBaseProperties = true)]
[JsonConfigDerivedType("folder_group")]
[Inject(InjectServiceLifetime.Transient)]
public class FolderGroupExecutionProgramObjectModel : DefaultExecutionProgramObjectModel {
	public FolderGroupExecutionProgramObjectModel() {
		this.MediaType = MediaType.FolderGroup;
	}
}