using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Objects;

namespace MediaDeck.Composition.Interfaces.MediaItemTypes.ViewModels;

/// <summary>
/// 一括サムネイル再生成ウィンドウに表示する、メディアタイプ毎の生成設定 ViewModel。
/// 各 MediaType ごとに固有の設定 (動画なら時間、PDF ならページ番号 等) を持つ。
/// </summary>
public interface IBulkThumbnailConfigViewModel {
	/// <summary>
	/// この設定が対象とするメディアタイプ。
	/// </summary>
	public MediaType MediaType {
		get;
	}

	/// <summary>
	/// 現在の設定値を、画面から独立した値として取り出す。
	/// </summary>
	/// <returns>設定値。</returns>
	public ThumbnailRegenerationSettings CreateSettings();

	/// <summary>
	/// <see cref="CreateSettings"/> で取り出した設定値を画面に戻す。
	/// </summary>
	/// <param name="settings">設定値。</param>
	public void ApplySettings(ThumbnailRegenerationSettings settings);
}