using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Objects;

namespace MediaDeck.Composition.Interfaces.MediaItemTypes.ViewModels;

public interface IThumbnailPickerViewModel {
	public MediaType MediaType {
		get;
	}

	/// <summary>
	/// 一覧でサムネイルを表示する枠の大きさを取得または設定します。不明な場合は null です。
	/// </summary>
	public ThumbnailDisplayArea? DisplayArea {
		get;
		set;
	}

	public BindableReactiveProperty<byte[]?> OriginalThumbnail {
		get;
	}

	/// <summary>
	/// 更新候補のサムネイル画像バイト配列を取得します。
	/// </summary>
	public BindableReactiveProperty<byte[]?> CandidateThumbnail {
		get;
	}

	/// <summary>
	/// 処理中かどうかを示すフラグを取得します。
	/// </summary>
	public BindableReactiveProperty<bool> IsBusy {
		get;
	}

	/// <summary>
	/// 保存が完了したかどうかを示すフラグを取得します。
	/// </summary>
	public BindableReactiveProperty<bool> IsSaved {
		get;
	}

	/// <summary>
	/// 直前のサムネイルの作成または保存に失敗したかどうかを示すフラグを取得します。
	/// </summary>
	public BindableReactiveProperty<bool> HasError {
		get;
	}

	public ReactiveCommand RecreateThumbnailCommand {
		get;
	}

	public ReactiveCommand PickThumbnailFromFileCommand {
		get;
	}

	public ReactiveCommand SaveCommand {
		get;
	}

	public Task RecreateThumbnailAsync();

	public Task SaveAsync();

	public Task LoadAsync(IMediaItemViewModel fileViewModel);
}