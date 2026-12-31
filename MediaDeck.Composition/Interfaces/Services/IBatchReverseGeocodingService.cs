using MediaDeck.Common.Base;
using MediaDeck.Composition.Objects;

namespace MediaDeck.Composition.Interfaces.Services;

/// <summary>
/// 登録済みの <c>Positions</c> レコードに対してオフライン逆ジオコーディングを一括適用するサービスです。
/// </summary>
public interface IBatchReverseGeocodingService : IServiceBase {
	/// <summary>
	/// 一括逆ジオコーディングを実行中かどうか。
	/// </summary>
	public ReadOnlyReactiveProperty<bool> IsRunning {
		get;
	}

	/// <summary>
	/// 現在の進捗情報。
	/// </summary>
	public ReadOnlyReactiveProperty<BatchReverseGeocodingProgress> Progress {
		get;
	}

	/// <summary>
	/// ライブラリ内の座標総数と未取得座標数を取得します。
	/// </summary>
	/// <param name="cancellationToken">キャンセルトークン。</param>
	/// <returns>座標件数。</returns>
	public Task<BatchReverseGeocodingCounts> GetCountsAsync(CancellationToken cancellationToken = default);

	/// <summary>
	/// 登録済み座標に対して逆ジオコーディングを一括実行し、結果をデータベースへ保存します。
	/// </summary>
	/// <param name="onlyUnacquired"><see langword="true"/> の場合は未取得座標のみ、<see langword="false"/> の場合は全座標を再取得します。</param>
	/// <param name="progress">進捗通知先。</param>
	/// <param name="cancellationToken">キャンセルトークン。</param>
	/// <returns>実行結果。</returns>
	public Task<BatchReverseGeocodingResult> RunAsync(
		bool onlyUnacquired,
		IProgress<BatchReverseGeocodingProgress>? progress = null,
		CancellationToken cancellationToken = default);

	/// <summary>
	/// 実行中の一括逆ジオコーディングをキャンセルします。
	/// </summary>
	public void Cancel();
}