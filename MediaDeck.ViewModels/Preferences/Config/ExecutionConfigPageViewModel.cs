using MediaDeck.Common.Base;
using MediaDeck.Common.Extensions;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces;
using MediaDeck.Composition.Interfaces.MediaItemTypes;
using MediaDeck.Composition.Interfaces.MediaItemTypes.ViewModels;
using MediaDeck.Composition.Stores.Config.Model;

namespace MediaDeck.ViewModels.Preferences.Config;

/// <summary>
/// 外部プログラム設定ページの ViewModel。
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

	private readonly ExecutionConfigModel _executionConfig;

	/// <summary>
	/// <see cref="ExecutionConfigPageViewModel"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="executionConfig">実行設定モデル。</param>
	/// <param name="mediaItemTypeService">メディアタイプサービス。</param>
	/// <param name="stringProvider">文字列プロバイダー。</param>
	public ExecutionConfigPageViewModel(ExecutionConfigModel executionConfig, IMediaItemTypeService mediaItemTypeService, IStringProvider stringProvider) {
		this._executionConfig = executionConfig;
		this.PageName = stringProvider.GetString("Config_Execution_Name");
		this.PageDescription = stringProvider.GetString("Config_Execution_Description");

		this.AvailableMediaTypes = Enum.GetValues<MediaType>().Where(x => x != MediaType.Unknown).ToArray();
		this.SelectedMediaType = new BindableReactiveProperty<MediaType>(this.AvailableMediaTypes[0]).AddTo(this.CompositeDisposable);
		this.AddExecutionProgramCommand = new ReactiveCommand().AddTo(this.CompositeDisposable);

		this.ExecutionPrograms =
			this._executionConfig
				.ExecutionPrograms
				.CreateViewWithDisposal(x => mediaItemTypeService.CreateExecutionConfigViewModel(x))
				.ToNotifyCollectionChangedWithDisposal()
				.AddTo(this.CompositeDisposable);

		this.HasPrograms = this._executionConfig.ExecutionPrograms
			.ObserveCountChanged(notifyCurrentCount: true)
			.Select(count => count > 0)
			.ToBindableReactiveProperty(this._executionConfig.ExecutionPrograms.Count > 0)
			.AddTo(this.CompositeDisposable);

		this.AddExecutionProgramCommand.Subscribe(_ => {
			this._executionConfig.AddExecutionProgram(this.SelectedMediaType.Value);
			// 新規追加した項目はすぐ編集できるよう自動展開する
			var lastProgram = this.ExecutionPrograms.LastOrDefault();
			lastProgram?.IsExpanded.Value = true;
		}).AddTo(this.CompositeDisposable);
	}

	/// <summary>
	/// 外部プログラムの一覧
	/// </summary>
	public INotifyCollectionChangedSynchronizedViewList<IExecutionProgramConfigViewModel> ExecutionPrograms {
		get;
	}

	/// <summary>
	/// 1件以上の外部プログラムが登録されているかどうか
	/// </summary>
	public BindableReactiveProperty<bool> HasPrograms {
		get;
	}

	/// <summary>
	/// プログラム追加コマンド
	/// </summary>
	public ReactiveCommand AddExecutionProgramCommand {
		get;
	}

	/// <summary>
	/// 選択されたメディアタイプ
	/// </summary>
	public BindableReactiveProperty<MediaType> SelectedMediaType {
		get;
	}

	/// <summary>
	/// 利用可能なメディアタイプの一覧
	/// </summary>
	public MediaType[] AvailableMediaTypes {
		get;
	}
}