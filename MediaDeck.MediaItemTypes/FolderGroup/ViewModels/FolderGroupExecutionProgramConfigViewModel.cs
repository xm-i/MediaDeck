using MediaDeck.Composition.Stores.Config.Model;
using MediaDeck.MediaItemTypes.Base.ViewModels;

namespace MediaDeck.MediaItemTypes.FolderGroup.ViewModels;

/// <summary>
/// フォルダグループ固有の実行設定用 ViewModel。
/// </summary>
/// <param name="executionConfig">実行設定モデル。</param>
/// <param name="filePickerService">ファイル選択サービス。</param>
[Inject(InjectServiceLifetime.Transient)]
public class FolderGroupExecutionProgramConfigViewModel(ExecutionConfigModel executionConfig, IFilePickerService filePickerService)
	: DefaultExecutionProgramConfigViewModel(executionConfig, filePickerService);