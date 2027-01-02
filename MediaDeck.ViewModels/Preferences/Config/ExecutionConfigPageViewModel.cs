using MediaDeck.Common.Base;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces;
using MediaDeck.Composition.Interfaces.MediaItemTypes;
using MediaDeck.Composition.Stores.Config.Model;

namespace MediaDeck.ViewModels.Preferences.Config;

/// <summary>
/// 既定の開き方と外部プログラムの設定ページの ViewModel。
/// </summary>
[Inject(InjectServiceLifetime.Transient)]
public class ExecutionConfigPageViewModel : ViewModelBase, IConfigPageViewModel {
	/// <inheritdoc />
	public string PageName {
		get;
	}

	/// <inheritdoc />
	public string PageIconGlyph {
		get;
	} = "\uE756";

	/// <inheritdoc />
	public string PageDescription {
		get;
	}

	/// <summary>
	/// <see cref="ExecutionConfigPageViewModel"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="executionConfig">実行設定モデル。</param>
	/// <param name="mediaItemTypeService">メディアタイプサービス。</param>
	/// <param name="stringProvider">文字列プロバイダー。</param>
	public ExecutionConfigPageViewModel(ExecutionConfigModel executionConfig, IMediaItemTypeService mediaItemTypeService, IStringProvider stringProvider) {
		this.PageName = stringProvider.GetString("Config_Execution_Name");
		this.PageDescription = stringProvider.GetString("Config_Execution_Description");
		this.MediaTypes = [.. Enum.GetValues<MediaType>()
			.Where(x => x != MediaType.Unknown)
			.Select(x => new ExecutionMediaTypeViewModel(x, executionConfig, mediaItemTypeService, stringProvider).AddTo(this.CompositeDisposable))];
	}

	/// <summary>
	/// メディア種別ごとの、既定の開き方と外部プログラムの一覧
	/// </summary>
	public IReadOnlyList<ExecutionMediaTypeViewModel> MediaTypes {
		get;
	}
}