using MediaDeck.Common.Utilities;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces.MediaItemTypes.Models;
using MediaDeck.Composition.Interfaces.Primitives;
using MediaDeck.Composition.Objects;

namespace MediaDeck.Composition.Interfaces.MediaItemTypes.ViewModels;

public interface IMediaItemViewModel {
	public IMediaItemModel FileModel {
		get;
	}

	public string FilePath {
		get;
	}

	public BindableReactiveProperty<string> ThumbnailFilePath {
		get;
	}

	/// <summary>
	/// 拡大表示時に使用する大きいサムネイル（画像は元ファイル）の URI
	/// </summary>
	public BindableReactiveProperty<string?> LargeThumbnailFilePath {
		get;
	}

	/// <summary>
	/// 詳細プレビュー等で使用する最良解像度のサムネイル URI（大きいサムネイル優先）
	/// </summary>
	public BindableReactiveProperty<string> BestThumbnailFilePath {
		get;
	}

	public bool Exists {
		get;
	}

	/// <summary>
	/// ファイルの読み取り状態を取得します。
	/// </summary>
	public FileHealthStatus HealthStatus {
		get;
	}

	/// <summary>
	/// 読み取り失敗時のエラーメッセージを取得します。
	/// </summary>
	public string? ErrorMessage {
		get;
	}

	/// <summary>
	/// 読み込みエラー状態であるかどうかを取得します。
	/// </summary>
	public bool HasReadError {
		get;
	}

	/// <summary>
	/// 読み込みエラーオーバーレイを表示するかどうかを取得します（ファイルが存在しない場合は不在表示を優先します）。
	/// </summary>
	public bool ShowReadErrorOverlay {
		get;
	}

	/// <summary>
	/// ファイル不在オーバーレイを表示するかどうかのリアクティブプロパティ
	/// </summary>
	public BindableReactiveProperty<bool> IsMissingOverlayVisible {
		get;
	}

	/// <summary>
	/// 読み込みエラーオーバーレイを表示するかどうかのリアクティブプロパティ
	/// </summary>
	public BindableReactiveProperty<bool> IsReadErrorOverlayVisible {
		get;
	}

	/// <summary>
	/// 中身がクラウドにしかないことを示す印を表示するかどうかのリアクティブプロパティ
	/// </summary>
	public BindableReactiveProperty<bool> IsCloudOnlyMarkVisible {
		get;
	}

	/// <summary>
	/// サムネイルの代わりに、クラウドにしかないことを大きく表示するかどうかのリアクティブプロパティ。
	/// クラウドのみのファイルのうち、サムネイルがまだないもので true になります。
	/// </summary>
	public BindableReactiveProperty<bool> IsCloudOnlyPlaceholderVisible {
		get;
	}

	/// <summary>
	/// 解像度のリアクティブプロパティ
	/// </summary>
	public BindableReactiveProperty<ComparableSize?> Resolution {
		get;
	}

	/// <summary>
	/// ファイルサイズのリアクティブプロパティ
	/// </summary>
	public BindableReactiveProperty<long> FileSize {
		get;
	}

	/// <summary>
	/// 作成日時のリアクティブプロパティ
	/// </summary>
	public BindableReactiveProperty<DateTime> CreationTime {
		get;
	}

	/// <summary>
	/// 評価のリアクティブプロパティ
	/// </summary>
	public BindableReactiveProperty<int> Rate {
		get;
	}

	/// <summary>
	/// お気に入りかどうかのリアクティブプロパティ
	/// </summary>
	public BindableReactiveProperty<bool> IsFavorite {
		get;
	}

	public MediaType MediaType {
		get;
	}

	public ILocation? Location {
		get;
	}

	public Task ExecuteFileAsync();
	public Task ExecuteFileAsync(IExecutionProgramObjectModel program);

	/// <summary>
	/// 指定した実行プログラムで、開始位置（動画の再生位置、PDF・アーカイブのページ）を渡してファイルを開きます。
	/// </summary>
	/// <param name="program">実行プログラム設定。</param>
	/// <param name="startPosition">開始位置。起動引数の開始位置のプレースホルダーに渡す。</param>
	/// <returns>非同期タスク。</returns>
	public Task ExecuteFileAsync(IExecutionProgramObjectModel program, StartPosition startPosition);

	public void RefreshThumbnail();
}