using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Objects;

namespace MediaDeck.Composition.Interfaces.MediaItemTypes.Models;

/// <summary>
/// 登録済みのメディアアイテムのサムネイルを作り直して保存する、メディアタイプごとの処理です。
/// 画面の状態に依存しないため、バックグラウンドから呼び出せます。
/// </summary>
public interface IThumbnailRegenerator {
	/// <summary>
	/// 対象とするメディアタイプ。
	/// </summary>
	public MediaType MediaType {
		get;
	}

	/// <summary>
	/// サムネイルを作り直してファイルと DB に保存し、<paramref name="target"/> のサムネイルの情報を更新します。
	/// </summary>
	/// <param name="target">対象のメディアアイテム。</param>
	/// <param name="settings">
	/// 作り直しに使う設定値。<c>null</c> の場合は、今のサムネイルと同じ方法（動画の再生位置・PDF のページ・アーカイブのエントリなど）で作り直します。
	/// </param>
	/// <param name="cancellationToken">キャンセルトークン。保存を始めたあとは中断しません。</param>
	/// <returns>
	/// 作り直した場合は <c>true</c>。別の画像ファイルを指定したサムネイルや画像のないアーカイブなど、作り直せない場合は何もせず <c>false</c>。
	/// </returns>
	public Task<bool> RegenerateAsync(IMediaItemModel target, ThumbnailRegenerationSettings? settings, CancellationToken cancellationToken);
}