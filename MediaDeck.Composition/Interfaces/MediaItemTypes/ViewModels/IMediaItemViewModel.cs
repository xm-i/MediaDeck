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
	/// プロパティ
	/// </summary>
	public Attributes<string> Properties {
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

	public void RefreshThumbnail();
}