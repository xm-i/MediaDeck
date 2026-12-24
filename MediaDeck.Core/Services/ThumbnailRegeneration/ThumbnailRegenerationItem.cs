using MediaDeck.Composition.Objects;

namespace MediaDeck.Core.Services.ThumbnailRegeneration;

/// <summary>
/// サムネイルを作り直す対象の 1 件です。画面を閉じても処理を続けられるよう、画面のオブジェクトは持ちません。
/// </summary>
/// <param name="target">対象の情報。</param>
/// <param name="settings">作り直しに使う設定値。今のサムネイルと同じ方法で作り直す場合は <see langword="null"/>。</param>
public sealed class ThumbnailRegenerationItem(ThumbnailRegenerationTarget target, ThumbnailRegenerationSettings? settings) {
	private volatile ThumbnailRegenerationProgress? _latestProgress;

	/// <summary>
	/// 対象の情報。
	/// </summary>
	public ThumbnailRegenerationTarget Target {
		get;
	} = target;

	/// <summary>
	/// 作り直しに使う設定値。今のサムネイルと同じ方法で作り直す場合は <see langword="null"/>。
	/// </summary>
	public ThumbnailRegenerationSettings? Settings {
		get;
	} = settings;

	/// <summary>
	/// 最後に通知した状態。まだ処理していない場合や、処理中にキャンセルされて結果が出なかった場合は <see langword="null"/>。
	/// 途中から進み具合を表示するときに、それまでの状態を知るために使います。
	/// </summary>
	public ThumbnailRegenerationProgress? LatestProgress {
		get {
			return this._latestProgress;
		}
		internal set {
			this._latestProgress = value;
		}
	}
}