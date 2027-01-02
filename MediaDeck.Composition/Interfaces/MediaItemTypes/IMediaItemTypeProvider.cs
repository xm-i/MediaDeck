using MediaDeck.Common.Utilities;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Tables;

namespace MediaDeck.Composition.Interfaces.MediaItemTypes;

public interface IMediaItemTypeProvider {
	public MediaType MediaType {
		get;
	}

	public IQueryable<MediaItem> IncludeTables(IQueryable<MediaItem> MediaItems);
	public bool IsTargetPath(string path);
	public MediaItemPathStatus GetPathStatus(string path);

	/// <summary>
	/// 指定されたファイルパスに対してこのメディアタイプ固有の実行処理を行う。
	/// </summary>
	/// <param name="filePath">実行対象のファイルパス</param>
	/// <param name="scopedServiceProvider">実行するタブのスコープを切ったサービスプロバイダー</param>
	/// <param name="program">使う実行プログラム。null の場合は既定のプログラム</param>
	/// <param name="startPosition">開始位置（動画の再生位置、PDF・アーカイブのページ）。起動引数の開始位置のプレースホルダーに渡す。ない場合は null</param>
	/// <returns>非同期タスク</returns>
	public Task ExecuteAsync(string filePath, IServiceProvider scopedServiceProvider, Models.IExecutionProgramObjectModel? program = null, StartPosition? startPosition = null);

	/// <summary>
	/// 指定した実行プログラムに開始位置（動画の再生位置、PDF・アーカイブのページ）を渡せるかどうかを判定します。
	/// </summary>
	/// <param name="program">実行プログラム設定</param>
	/// <returns>開始位置を渡せる場合は <c>true</c>。既定では渡せない</returns>
	public bool CanPassStartPosition(Models.IExecutionProgramObjectModel program) {
		return false;
	}

	/// <summary>
	/// 内部ビューアで開くかどうかを判定します。
	/// </summary>
	/// <param name="program">使う実行プログラム。null の場合は既定のプログラム</param>
	/// <returns>内部ビューアで開く場合は <c>true</c>。既定では内部ビューアで開かない</returns>
	public bool OpensInViewer(Models.IExecutionProgramObjectModel? program = null) {
		return false;
	}

	/// <summary>
	/// 外部のアプリでも内部ビューアでもなく、<see cref="ExecuteAsync"/> が MediaDeck の一覧に中身を表示するかどうかを判定します（フォルダグループ）。
	/// </summary>
	/// <param name="program">使う実行プログラム。null の場合は既定のプログラム</param>
	/// <returns>一覧に中身を表示する場合は <c>true</c>。既定では表示しない</returns>
	public bool OpensInApp(Models.IExecutionProgramObjectModel? program = null) {
		return false;
	}
}

/// <summary>
/// ファイルシステム上のファイル（またはフォルダー）の状態です。
/// </summary>
public readonly struct MediaItemPathStatus {
	/// <summary>
	/// <see cref="MediaItemPathStatus"/> 構造体の新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="exists">存在するか否か</param>
	/// <param name="fileSize">ファイルサイズ</param>
	/// <param name="creationTime">作成日時</param>
	/// <param name="modifiedTime">更新日時</param>
	/// <param name="lastAccessTime">最終アクセス日時</param>
	/// <param name="isCloudOnly">中身がクラウドにしかないか否か</param>
	public MediaItemPathStatus(bool exists, long fileSize, DateTime creationTime, DateTime modifiedTime, DateTime lastAccessTime, bool isCloudOnly = false) {
		this.Exists = exists;
		this.FileSize = fileSize;
		this.CreationTime = creationTime;
		this.ModifiedTime = modifiedTime;
		this.LastAccessTime = lastAccessTime;
		this.IsCloudOnly = isCloudOnly;
	}

	public bool Exists {
		get;
	}

	public long FileSize {
		get;
	}

	public DateTime CreationTime {
		get;
	}

	public DateTime ModifiedTime {
		get;
	}

	public DateTime LastAccessTime {
		get;
	}

	/// <summary>
	/// 中身がクラウドにしかなく、PC にダウンロードされていないか否か
	/// </summary>
	public bool IsCloudOnly {
		get;
	}
}