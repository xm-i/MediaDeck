using MediaDeck.Common.Base;
using MediaDeck.Common.Utilities;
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
	/// プロパティ一覧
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
	/// 使用回数
	/// </summary>
	public BindableReactiveProperty<double> UsageCount {
		get;
	}

	/// <summary>
	/// メタデータ
	/// </summary>
	public BindableReactiveProperty<MediaMetadata?> Metadata {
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
	/// <see cref="PropertiesDetailViewModel"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="model">プロパティ詳細モデル</param>
	/// <param name="clipboardService">クリップボード操作サービス</param>
	public PropertiesDetailViewModel(PropertiesDetailModel model, IClipboardService clipboardService) {
		this._model = model.AddTo(this.CompositeDisposable);
		this.TargetFiles.AddTo(this.CompositeDisposable);
		this.UpdateRateCommand.AddTo(this.CompositeDisposable);
		this.UpdateDescriptionCommand.AddTo(this.CompositeDisposable);
		this.CopyFilePathCommand.AddTo(this.CompositeDisposable);

		this.RepresentativeFilePath = model.RepresentativeFilePath.ToBindableReactiveProperty(string.Empty).AddTo(this.CompositeDisposable);
		this.Properties = model.Properties.ToBindableReactiveProperty([]).AddTo(this.CompositeDisposable);
		this.Rate = model.Rate.ToBindableReactiveProperty().AddTo(this.CompositeDisposable);
		this.RateCaption = this.Rate
			.Select(RateDisplayUtility.ToCaptionText)
			.ToBindableReactiveProperty(RateDisplayUtility.ToCaptionText(this.Rate.Value))
			.AddTo(this.CompositeDisposable);
		this.Description = model.Description.ToBindableReactiveProperty(string.Empty).AddTo(this.CompositeDisposable);
		this.UsageCount = model.UsageCount.ToBindableReactiveProperty().AddTo(this.CompositeDisposable);
		this.Metadata = model.Metadata.ToBindableReactiveProperty().AddTo(this.CompositeDisposable);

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

		this.UpdateRateCommand.SubscribeAwait(async (x, ct) => {
			if (!double.IsInteger(x) || this.TargetFiles.Value is null) {
				return;
			}
			await model.UpdateRateAsync(this.TargetFileModels, (int)x);
		}, AwaitOperation.Drop).AddTo(this.CompositeDisposable);

		this.UpdateDescriptionCommand.SubscribeAwait(async (x, ct) => {
			await model.UpdateDescriptionAsync(x.File, x.Description);
		}, AwaitOperation.Sequential).AddTo(this.CompositeDisposable);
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
}