using MediaDeck.Common.Objects;
using MediaDeck.Common.Utilities;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces.Primitives;
using MediaDeck.Composition.Interfaces.Tags;
using MediaDeck.Composition.Objects;
using MediaDeck.Composition.Tables;
using MediaDeck.Composition.Tables.Metadata;

namespace MediaDeck.Composition.Interfaces.MediaItemTypes.Models;

public interface IMediaItemModel : IDisposable {
	/// <summary>
	/// プロパティ変更通知
	/// </summary>
	public Observable<Unit> Changed {
		get;
	}

	public MediaType MediaType {
		get;
	}

	public long Id {
		get;
	}

	public string FilePath {
		get;
	}

	/// <summary>
	/// ディレクトリパス
	/// </summary>
	public string DirectoryPath {
		get;
		set;
	}

	public string? ThumbnailFilePath {
		get;
		set;
	}

	public int ThumbnailSize {
		get;
		set;
	}

	/// <summary>
	/// 大きいサムネイルファイルパス
	/// </summary>
	public string? LargeThumbnailFilePath {
		get;
		set;
	}

	/// <summary>
	/// 大きいサムネイル作成サイズ（未作成の場合は null）
	/// </summary>
	public int? LargeThumbnailSize {
		get;
		set;
	}

	public bool Exists {
		get;
		set;
	}

	/// <summary>
	/// ファイルの読み取り状態
	/// </summary>
	public FileHealthStatus HealthStatus {
		get;
		set;
	}

	/// <summary>
	/// 読み取り失敗時のエラーメッセージ（正常時は null）
	/// </summary>
	public string? ErrorMessage {
		get;
		set;
	}

	/// <summary>
	/// 座標
	/// </summary>
	public ILocation? Location {
		get;
		set;
	}

	/// <summary>
	/// タグリスト
	/// </summary>
	public List<ITagModel> Tags {
		get;
		set;
	}

	/// <summary>
	/// 解像度
	/// </summary>
	public ComparableSize? Resolution {
		get;
		set;
	}

	/// <summary>
	/// 再生時間（秒）
	/// </summary>
	public double? Duration {
		get;
		set;
	}

	/// <summary>
	/// サムネイルに使ったフレームの再生位置（秒）。動画以外、または不明な場合は <c>null</c>。
	/// </summary>
	public double? ThumbnailTime {
		get;
		set;
	}

	/// <summary>
	/// PDF のサムネイルに使ったページの番号（1 始まり）。PDF 以外、または不明な場合は <c>null</c>。
	/// </summary>
	public int? ThumbnailPage {
		get;
		set;
	}

	/// <summary>
	/// アーカイブのサムネイルに使った画像のエントリ名。アーカイブ以外、または不明な場合は <c>null</c>。
	/// </summary>
	public string? ThumbnailEntry {
		get;
		set;
	}

	/// <summary>
	/// 評価
	/// </summary>
	public int Rate {
		get;
		set;
	}

	/// <summary>
	/// 使用回数
	/// </summary>
	public int UsageCount {
		get;
		set;
	}

	/// <summary>
	/// 説明
	/// </summary>
	public string Description {
		get;
		set;
	}

	/// <summary>
	/// 撮影日時（無い場合は null）
	/// </summary>
	public DateTime? TakenTime {
		get;
		set;
	}

	/// <summary>
	/// カメラのメーカー
	/// </summary>
	public string? CameraMake {
		get;
		set;
	}

	/// <summary>
	/// カメラの機種
	/// </summary>
	public string? CameraModel {
		get;
		set;
	}

	/// <summary>
	/// レンズの機種
	/// </summary>
	public string? LensModel {
		get;
		set;
	}

	/// <summary>
	/// 作成日時
	/// </summary>
	public DateTime CreationTime {
		get;
		set;
	}

	/// <summary>
	/// 編集日時
	/// </summary>
	public DateTime ModifiedTime {
		get;
		set;
	}

	/// <summary>
	/// 最終アクセス日時
	/// </summary>
	public DateTime LastAccessTime {
		get;
		set;
	}

	/// <summary>
	/// 登録日時
	/// </summary>
	public DateTime RegisteredTime {
		get;
		set;
	}


	/// <summary>
	/// ファイルサイズ
	/// </summary>
	public long FileSize {
		get;
		set;
	}

	/// <summary>
	/// プロパティ
	/// </summary>
	public Attributes<string> Properties {
		get;
	}

	/// <summary>
	/// メタデータ
	/// </summary>
	public MediaMetadata? Metadata {
		get;
		set;
	}

	/// <summary>
	/// 追加情報
	/// </summary>
	public MediaItemAdditionalInfo? AdditionalInfo {
		get;
		set;
	}

	public Task UpdateRateAsync(int rate);

	public Task IncrementUsageCountAsync();

	public Task UpdateDescriptionAsync(string description);

	public Task ExecuteFileAsync();
	public Task ExecuteFileAsync(IExecutionProgramObjectModel program);

	/// <summary>
	/// 指定した実行プログラムで、開始位置（動画の再生位置、PDF・アーカイブのページ）を渡してファイルを開きます。
	/// </summary>
	/// <param name="program">実行プログラム設定。</param>
	/// <param name="startPosition">開始位置。起動引数の開始位置のプレースホルダーに渡す。</param>
	/// <returns>非同期タスク。</returns>
	public Task ExecuteFileAsync(IExecutionProgramObjectModel program, StartPosition startPosition);

	/// <summary>
	/// 指定した実行プログラムに開始位置（動画の再生位置、PDF・アーカイブのページ）を渡せるかどうかを判定します。
	/// </summary>
	/// <param name="program">実行プログラム設定。</param>
	/// <returns>開始位置を渡せる場合は <c>true</c>。既定では渡せない。</returns>
	public bool CanPassStartPosition(IExecutionProgramObjectModel program) {
		return false;
	}

	/// <summary>
	/// モデルのプロパティ変更を購読者へ通知します。
	/// </summary>
	public void NotifyChanged();
}