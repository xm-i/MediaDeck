using GenJsonConfig.Attributes;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces.Files;

namespace MediaDeck.Core.Models.Files.Filter.FilterItemObjects;

/// <summary>
/// ファイルタイプフィルターアイテムオブジェクト
/// </summary>
/// <remarks>
/// 以前の版は画像か動画かを <see cref="IsVideo"/> だけで保存していた。
/// 現在は <see cref="MediaType"/> を保存し、<see cref="MediaType"/> がない古い設定は <see cref="IsVideo"/> から復元する。
/// </remarks>
[GenerateJsonConfigDto]
[JsonConfigDerivedType("mediaType")]
[Inject(InjectServiceLifetime.Transient)]

public class MediaTypeFilterItemObject : IFilterItemObject {
	/// <summary>
	/// 明示的に指定されたメディアタイプ。未指定の場合は <c>null</c>。
	/// </summary>
	private MediaType? _mediaType;

	/// <summary>
	/// 古い設定から読み込んだ「動画ファイルか否か」。未指定の場合は <c>null</c>。
	/// </summary>
	private bool? _legacyIsVideo;

	/// <summary>
	/// 表示名
	/// </summary>
	public string DisplayName {
		get {
			return this.MediaType switch {
				MediaType.Image => "Image file",
				MediaType.Video => "Video file",
				MediaType.Pdf => "PDF file",
				MediaType.Archive => "Archive file",
				MediaType.FolderGroup => "Folder group",
				_ => $"{this.MediaType} file"
			};
		}
	}

	/// <summary>
	/// 絞り込むメディアタイプ
	/// </summary>
	/// <remarks>
	/// 指定されていない場合は、古い設定の <see cref="IsVideo"/> から決める（<c>true</c> なら動画、それ以外は画像）。
	/// </remarks>
	public MediaType MediaType {
		get {
			return this._mediaType ?? (this._legacyIsVideo == true ? MediaType.Video : MediaType.Image);
		}
		set {
			this._mediaType = value;
		}
	}

	/// <summary>
	/// 動画ファイルか否か（古い設定との互換用）
	/// </summary>
	/// <remarks>
	/// 取得すると、<see cref="MediaType"/> が動画なら <c>true</c>、画像なら <c>false</c>、それ以外は <c>null</c> を返す。
	/// 設定した値は、<see cref="MediaType"/> が指定されていないときだけ使う。
	/// JSON の項目の順番によらず <see cref="MediaType"/> が優先されるよう、値は別に持つ。
	/// 画像・動画の場合はこの値も保存するため、以前の版でも同じ条件として読み込める。
	/// </remarks>
	public bool? IsVideo {
		get {
			return this.MediaType switch {
				MediaType.Video => true,
				MediaType.Image => false,
				_ => null
			};
		}
		set {
			this._legacyIsVideo = value;
		}
	}

	/// <summary>
	/// <see cref="MediaTypeFilterItemObject"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	public MediaTypeFilterItemObject() {
	}
}