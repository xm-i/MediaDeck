using MediaDeck.Common.Base;
using MediaDeck.Common.Utilities;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces;
using MediaDeck.Composition.Interfaces.MediaItemTypes.Models;
using MediaDeck.Composition.Interfaces.Services;
using MediaDeck.Composition.Tables.Metadata;
using MediaDeck.Core.Models.Files;
using MediaDeck.Core.Primitives;

namespace MediaDeck.ViewModels.Panes.DetailPanes;

/// <summary>
/// プロパティ詳細ペイン（メタデータ・評価・説明文・共通プロパティ）の ViewModel。
/// </summary>
[Inject(InjectServiceLifetime.Scoped)]
public class PropertiesDetailViewModel : ViewModelBase {
	private readonly PropertiesDetailModel _model;
	private readonly FileReanalyzer _fileReanalyzer;
	private readonly IStringProvider _stringProvider;

	/// <summary>
	/// 説明文の編集を始めたときの対象ファイル（編集中に選択が変わっても、編集を始めたファイルに保存するため）
	/// </summary>
	private IMediaItemModel? _descriptionEditTarget;

	/// <summary>
	/// 説明文の編集を始めたときの内容（変更がなければ保存しないため）
	/// </summary>
	private string _descriptionAtEditStart = string.Empty;

	/// <summary>
	/// 対象ファイル群
	/// </summary>
	public BindableReactiveProperty<IMediaItemModel[]?> TargetFiles {
		get;
	} = new();

	private IMediaItemModel[] TargetFileModels {
		get {
			return this.TargetFiles.Value ?? Array.Empty<IMediaItemModel>();
		}
	}

	/// <summary>
	/// 代表ファイルパス
	/// </summary>
	public BindableReactiveProperty<string> RepresentativeFilePath {
		get;
	}

	/// <summary>
	/// プロパティ一覧（値のない項目を除き、末尾に使用回数を加えたもの）
	/// </summary>
	public BindableReactiveProperty<FileProperty[]> Properties {
		get;
	}

	/// <summary>
	/// 評価値
	/// </summary>
	public BindableReactiveProperty<double> Rate {
		get;
	}

	/// <summary>
	/// 評価コントロールに表示するキャプション（複数選択時は平均値。未評価の場合は空文字列）
	/// </summary>
	public BindableReactiveProperty<string> RateCaption {
		get;
	}

	/// <summary>
	/// 説明文
	/// </summary>
	public BindableReactiveProperty<string> Description {
		get;
	}

	/// <summary>
	/// メタデータ
	/// </summary>
	public BindableReactiveProperty<MediaMetadata?> Metadata {
		get;
	}

	/// <summary>
	/// 読み込みエラー状態のファイルが含まれるかどうか
	/// </summary>
	public BindableReactiveProperty<bool> HasReadError {
		get;
	}

	/// <summary>
	/// 読み込みエラーの表示用メッセージ
	/// </summary>
	public BindableReactiveProperty<string> ReadErrorMessage {
		get;
	}

	/// <summary>
	/// 再読み込み処理を実行中かどうか
	/// </summary>
	public BindableReactiveProperty<bool> IsReanalyzing {
		get;
	}

	/// <summary>
	/// エクスプローラーで開く操作が有効かどうか（単一選択かつパスあり）
	/// </summary>
	public BindableReactiveProperty<bool> CanOpenInExplorer {
		get;
	}

	/// <summary>
	/// 評価値更新コマンド
	/// </summary>
	public ReactiveCommand<double> UpdateRateCommand {
		get;
	} = new();

	/// <summary>
	/// 説明文更新コマンド（対象ファイルと新しい説明文を受け取る）
	/// </summary>
	public ReactiveCommand<(IMediaItemModel File, string Description)> UpdateDescriptionCommand {
		get;
	} = new();

	/// <summary>
	/// 代表ファイルのパスをクリップボードにコピーするコマンド
	/// </summary>
	public ReactiveCommand CopyFilePathCommand {
		get;
	} = new();

	/// <summary>
	/// 読み込みエラー状態のファイルを再解析するコマンド
	/// </summary>
	public ReactiveCommand ReanalyzeCommand {
		get;
	}

	/// <summary>
	/// 代表ファイルの場所をエクスプローラーで開くコマンド
	/// </summary>
	public ReactiveCommand OpenInExplorerCommand {
		get;
	}

	/// <summary>
	/// <see cref="PropertiesDetailViewModel"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="model">プロパティ詳細モデル</param>
	/// <param name="clipboardService">クリップボード操作サービス</param>
	/// <param name="fileReanalyzer">ファイル再解析サービス</param>
	/// <param name="stringProvider">文字列プロバイダー</param>
	public PropertiesDetailViewModel(
		PropertiesDetailModel model,
		IClipboardService clipboardService,
		FileReanalyzer fileReanalyzer,
		IStringProvider stringProvider) {
		this._model = model.AddTo(this.CompositeDisposable);
		this._fileReanalyzer = fileReanalyzer;
		this._stringProvider = stringProvider;
		this.TargetFiles.AddTo(this.CompositeDisposable);
		this.UpdateRateCommand.AddTo(this.CompositeDisposable);
		this.UpdateDescriptionCommand.AddTo(this.CompositeDisposable);
		this.CopyFilePathCommand.AddTo(this.CompositeDisposable);

		this.RepresentativeFilePath = model.RepresentativeFilePath.ToBindableReactiveProperty(string.Empty).AddTo(this.CompositeDisposable);
		this.Properties = model.Properties.Select(this.ToDisplayProperties).ToBindableReactiveProperty([]).AddTo(this.CompositeDisposable);
		this.Rate = model.Rate.ToBindableReactiveProperty().AddTo(this.CompositeDisposable);
		this.RateCaption = this.Rate
			.Select(RateDisplayUtility.ToCaptionText)
			.ToBindableReactiveProperty(RateDisplayUtility.ToCaptionText(this.Rate.Value))
			.AddTo(this.CompositeDisposable);
		this.Description = model.Description.ToBindableReactiveProperty(string.Empty).AddTo(this.CompositeDisposable);
		this.Metadata = model.Metadata.ToBindableReactiveProperty().AddTo(this.CompositeDisposable);
		this.HasReadError = model.HasReadError.ToBindableReactiveProperty(false).AddTo(this.CompositeDisposable);
		this.ReadErrorMessage = model.ReadErrorCount
			.CombineLatest(model.ErrorMessage, (count, msg) => {
				if (count > 1) {
					return this._stringProvider.GetPluralString("Details_ReadError_MultipleFormat", count);
				}
				if (!string.IsNullOrWhiteSpace(msg)) {
					return msg;
				}
				return this._stringProvider.GetString("Details_ReadError_UnknownReason");
			})
			.ToBindableReactiveProperty(string.Empty)
			.AddTo(this.CompositeDisposable);
		this.IsReanalyzing = new BindableReactiveProperty<bool>(false).AddTo(this.CompositeDisposable);
		this.CanOpenInExplorer = this.RepresentativeFilePath
			.Select(path => !string.IsNullOrWhiteSpace(path))
			.ToBindableReactiveProperty(false)
			.AddTo(this.CompositeDisposable);

		this.ReanalyzeCommand = this.HasReadError
			.CombineLatest(this.IsReanalyzing, (hasError, running) => hasError && !running)
			.ToReactiveCommand(false)
			.AddTo(this.CompositeDisposable);
		this.ReanalyzeCommand.SubscribeAwait(async (_, ct) => {
			await this.ReanalyzeErrorFilesAsync(ct);
		}, AwaitOperation.Sequential).AddTo(this.CompositeDisposable);

		this.OpenInExplorerCommand = this.CanOpenInExplorer
			.ToReactiveCommand(false)
			.AddTo(this.CompositeDisposable);
		this.OpenInExplorerCommand.Subscribe(_ => {
			var path = this.RepresentativeFilePath.Value;
			if (!string.IsNullOrWhiteSpace(path) && (File.Exists(path) || Directory.Exists(path))) {
				ShellUtility.ShowInExplorer(path);
			}
		}).AddTo(this.CompositeDisposable);

		this.CopyFilePathCommand.Subscribe(_ => {
			var path = this.RepresentativeFilePath.Value;
			if (!string.IsNullOrEmpty(path)) {
				clipboardService.SetText(path);
			}
		}).AddTo(this.CompositeDisposable);

		this.TargetFiles
			.Where(x => x != null)
			.Subscribe(_ => this._model.Refresh(this.TargetFileModels))
			.AddTo(this.CompositeDisposable);

		// 保存中も操作を続けられるため、続けて変更した場合も順に保存する。
		// 保存を待つ間に選択が変わることがあるため、対象のファイルは操作した時点のものに固定する
		this.UpdateRateCommand
			.Where(x => double.IsInteger(x) && this.TargetFiles.Value is not null)
			.Select(x => (Files: this.TargetFileModels, Rate: (int)x))
			.SubscribeAwait(async (x, ct) => {
				await model.UpdateRateAsync(x.Files, x.Rate);
			}, AwaitOperation.Sequential).AddTo(this.CompositeDisposable);

		this.UpdateDescriptionCommand.SubscribeAwait(async (x, ct) => {
			await model.UpdateDescriptionAsync(x.File, x.Description);
		}, AwaitOperation.Sequential).AddTo(this.CompositeDisposable);
	}

	/// <summary>
	/// モデルのプロパティ一覧を表示用に変換します。値のない項目を除き、末尾に使用回数（複数選択時は平均）を加えます。
	/// </summary>
	/// <param name="properties">モデルのプロパティ一覧</param>
	/// <returns>表示用のプロパティ一覧</returns>
	private FileProperty[] ToDisplayProperties(FileProperty[] properties) {
		if (properties.Length == 0) {
			return [];
		}
		// モデルは Properties より先に UsageCount を更新するため、ここでは最新の値を読める
		var usageCount = new FileProperty(
			this._stringProvider.GetString("Details_Property_UsageCount"),
			[new ValueCountPair<string?>(this._model.UsageCount.Value.ToString("0.##"), 1)],
			this._stringProvider.GetString("Details_Property_UsageCount_ToolTip"));
		return [
			.. properties.Where(x => x.HasMultipleValues || !string.IsNullOrEmpty(x.RepresentativeValue.Value)),
			usageCount
		];
	}

	/// <summary>
	/// 説明文の編集を開始します。編集対象のファイルと、開始時点の内容を記録します。
	/// </summary>
	public void BeginDescriptionEdit() {
		this._descriptionEditTarget = this.TargetFileModels.FirstOrDefault();
		this._descriptionAtEditStart = this.Description.Value ?? string.Empty;
	}

	/// <summary>
	/// 説明文の編集を確定します。内容が変わっていれば、編集を始めたときのファイルに保存します。
	/// </summary>
	/// <param name="text">入力欄の現在の内容</param>
	public void CommitDescriptionEdit(string text) {
		var target = this._descriptionEditTarget;
		this._descriptionEditTarget = null;
		if (target is null || text == this._descriptionAtEditStart) {
			return;
		}
		this._descriptionAtEditStart = text;
		this.UpdateDescriptionCommand.Execute((target, text));
	}

	/// <summary>
	/// 選択対象のうち読み込みエラー状態のファイルを再解析します。結果は通知ストリーム経由でインプレース反映されます。
	/// </summary>
	private async Task ReanalyzeErrorFilesAsync(CancellationToken ct) {
		var errorTargets = this.TargetFileModels
			.Where(x => x.HealthStatus == FileHealthStatus.ReadError)
			.ToArray();
		var targets = errorTargets.Length > 0 ? errorTargets : this.TargetFileModels;
		if (targets.Length == 0) {
			return;
		}
		this.IsReanalyzing.Value = true;
		try {
			await this._fileReanalyzer.ReanalyzeAsync(targets, ct);
		} finally {
			if (!this.IsReanalyzing.IsCompletedOrDisposed) {
				this.IsReanalyzing.Value = false;
			}
		}
	}
}