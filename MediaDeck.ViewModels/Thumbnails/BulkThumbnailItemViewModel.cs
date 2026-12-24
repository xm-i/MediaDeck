using MediaDeck.Common.Base;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces;
using MediaDeck.Composition.Interfaces.MediaItemTypes.ViewModels;
using MediaDeck.Core.Services.ThumbnailRegeneration;

namespace MediaDeck.ViewModels.Thumbnails;

/// <summary>
/// 一括サムネイル再生成における各アイテムの処理状態。
/// </summary>
public enum BulkRegenerationStatus {
	/// <summary>未処理</summary>
	Pending,
	/// <summary>処理中</summary>
	Processing,
	/// <summary>完了</summary>
	Completed,
	/// <summary>失敗</summary>
	Failed,
	/// <summary>スキップ</summary>
	Skipped
}

/// <summary>
/// 一括サムネイル再生成ウィンドウの 1 アイテム ViewModel。
/// </summary>
public class BulkThumbnailItemViewModel : ViewModelBase {
	private readonly IStringProvider _stringProvider;
	private readonly ThumbnailRegenerationTarget _target;

	/// <summary>
	/// 選択したメディアアイテムから、<see cref="BulkThumbnailItemViewModel"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="source">対象メディアアイテムViewModel</param>
	/// <param name="stringProvider">文字列プロバイダー</param>
	public BulkThumbnailItemViewModel(IMediaItemViewModel source, IStringProvider stringProvider) : this(CreateTarget(source), stringProvider) {
	}

	/// <summary>
	/// 対象の情報から、<see cref="BulkThumbnailItemViewModel"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="target">対象の情報</param>
	/// <param name="stringProvider">文字列プロバイダー</param>
	public BulkThumbnailItemViewModel(ThumbnailRegenerationTarget target, IStringProvider stringProvider) {
		this._target = target;
		this._stringProvider = stringProvider;
		this.DisplayName = BulkThumbnailMediaTypeHelper.ExtractDisplayName(target.FilePath);
		this.DirectoryPath = BulkThumbnailMediaTypeHelper.ExtractDirectoryPath(target.FilePath);
		this.MediaIconGlyph = BulkThumbnailMediaTypeHelper.GetIconGlyph(target.MediaType);
		this.MediaTypeDisplayName = BulkThumbnailMediaTypeHelper.GetDisplayName(target.MediaType, stringProvider);
		this.ThumbnailFilePath = new BindableReactiveProperty<string>(target.ThumbnailUri).AddTo(this.CompositeDisposable);
		this.Status = new BindableReactiveProperty<BulkRegenerationStatus>(BulkRegenerationStatus.Pending).AddTo(this.CompositeDisposable);
		this.StatusText = new BindableReactiveProperty<string>(this.GetStatusDisplayText(BulkRegenerationStatus.Pending)).AddTo(this.CompositeDisposable);
		this.ErrorMessage = new BindableReactiveProperty<string?>().AddTo(this.CompositeDisposable);
		this.Status
			.Select(this.GetStatusDisplayText)
			.Subscribe(x => this.StatusText.Value = x)
			.AddTo(this.CompositeDisposable);
	}

	/// <summary>
	/// バックグラウンドの処理に渡す対象の情報。サムネイルは今表示しているものにします。
	/// </summary>
	public ThumbnailRegenerationTarget Target {
		get {
			return this._target with {
				ThumbnailUri = this.ThumbnailFilePath.Value
			};
		}
	}

	/// <summary>
	/// 対象ファイルのパス。
	/// </summary>
	public string FilePath {
		get {
			return this._target.FilePath;
		}
	}

	/// <summary>
	/// 表示用のファイル名またはフォルダ名。
	/// </summary>
	public string DisplayName {
		get;
	}

	/// <summary>
	/// 親ディレクトリのパス。
	/// </summary>
	public string DirectoryPath {
		get;
	}

	/// <summary>
	/// 対象アイテムのメディアタイプ。
	/// </summary>
	public MediaType MediaType {
		get {
			return this._target.MediaType;
		}
	}

	/// <summary>
	/// 読み込みエラー状態のアイテムかどうか。
	/// </summary>
	public bool HasReadError {
		get {
			return this._target.HasReadError;
		}
	}

	/// <summary>
	/// メディアタイプに対応するアイコングリフ。
	/// </summary>
	public string MediaIconGlyph {
		get;
	}

	/// <summary>
	/// ローカライズ済みのメディアタイプ表示名。
	/// </summary>
	public string MediaTypeDisplayName {
		get;
	}

	/// <summary>
	/// 一括再生成ウィンドウでのプレビュー表示用サムネイル URI。
	/// 選択元の一覧が再検索などで破棄された後も安全に表示・更新できるよう独立して保持する。
	/// </summary>
	public BindableReactiveProperty<string> ThumbnailFilePath {
		get;
	}

	/// <summary>
	/// 処理状態。
	/// </summary>
	public BindableReactiveProperty<BulkRegenerationStatus> Status {
		get;
	}

	/// <summary>
	/// 処理状態の表示テキスト。
	/// </summary>
	public BindableReactiveProperty<string> StatusText {
		get;
	}

	/// <summary>
	/// エラー発生時のメッセージ。
	/// </summary>
	public BindableReactiveProperty<string?> ErrorMessage {
		get;
	}

	/// <summary>
	/// プレビュー表示用のサムネイル URI を、作り直したサムネイルに更新します。
	/// 同じパスのファイルを上書きした場合でも表示が変わるよう、更新時刻を URI に付けます。
	/// </summary>
	/// <param name="thumbnailFilePath">作り直したサムネイルのファイルパス。</param>
	public void RefreshPreviewThumbnail(string? thumbnailFilePath) {
		if (this.ThumbnailFilePath.IsCompletedOrDisposed || string.IsNullOrEmpty(thumbnailFilePath)) {
			return;
		}
		this.ThumbnailFilePath.Value = ToFileUri(thumbnailFilePath, DateTime.Now.Ticks);
	}

	/// <summary>
	/// 選択したメディアアイテムから、対象の情報を取り出します。
	/// </summary>
	/// <param name="source">対象メディアアイテムViewModel</param>
	/// <returns>対象の情報。</returns>
	private static ThumbnailRegenerationTarget CreateTarget(IMediaItemViewModel source) {
		return new ThumbnailRegenerationTarget(source.FileModel.Id, source.MediaType, source.FilePath) {
			ThumbnailUri = source.ThumbnailFilePath is { IsCompletedOrDisposed: false } thumbnail ? thumbnail.Value : string.Empty,
			HasReadError = source.HasReadError
		};
	}

	private static string ToFileUri(string filePath, long refreshTicks) {
		var baseUri = Uri.TryCreate(filePath, UriKind.Absolute, out var uri) && uri.IsFile
			? uri.AbsoluteUri
			: $"file:///{filePath}";
		return $"{baseUri}?refresh={refreshTicks}";
	}

	private string GetStatusDisplayText(BulkRegenerationStatus status) {
		return status switch {
			BulkRegenerationStatus.Pending => this._stringProvider.GetString("BulkThumbnail_Status_Pending"),
			BulkRegenerationStatus.Processing => this._stringProvider.GetString("BulkThumbnail_Status_Processing"),
			BulkRegenerationStatus.Completed => this._stringProvider.GetString("BulkThumbnail_Status_Completed"),
			BulkRegenerationStatus.Failed => this._stringProvider.GetString("BulkThumbnail_Status_Failed"),
			BulkRegenerationStatus.Skipped => this._stringProvider.GetString("BulkThumbnail_Status_Skipped"),
			_ => this._stringProvider.GetString("BulkThumbnail_Status_Pending")
		};
	}
}