namespace MediaDeck.Composition.Objects;

/// <summary>
/// ライブラリ内の座標レコード件数です。
/// </summary>
/// <param name="TotalPositions">登録されている座標レコードの総数。</param>
/// <param name="UnacquiredPositions">逆ジオコーディング未取得（<c>IsAcquired == false</c>）の座標レコード数。</param>
public sealed record BatchReverseGeocodingCounts(int TotalPositions, int UnacquiredPositions);

/// <summary>
/// 一括逆ジオコーディングの進捗情報です。
/// </summary>
/// <param name="ProcessedCount">処理済みの座標数。</param>
/// <param name="TotalCount">対象となる座標の総数。</param>
/// <param name="ResolvedCount">住所が解決できた座標数。</param>
/// <param name="NoMatchCount">該当する行政区画が見つからなかった座標数（不正座標を含む）。</param>
public sealed record BatchReverseGeocodingProgress(
	int ProcessedCount,
	int TotalCount,
	int ResolvedCount,
	int NoMatchCount) {
	/// <summary>
	/// 待機・空状態を表す進捗情報。
	/// </summary>
	public static BatchReverseGeocodingProgress Empty {
		get;
	} = new(0, 0, 0, 0);

	/// <summary>
	/// 0.0〜1.0 の範囲にクランプされた進捗率。
	/// </summary>
	public double ProgressRatio {
		get {
			return this.TotalCount > 0
				? Math.Clamp((double)this.ProcessedCount / this.TotalCount, 0.0, 1.0)
				: 0.0;
		}
	}
}

/// <summary>
/// 一括逆ジオコーディングの終了ステータスです。
/// </summary>
public enum BatchReverseGeocodingStatus {
	/// <summary>
	/// すべての対象座標の処理が完了した。
	/// </summary>
	Completed,

	/// <summary>
	/// キャンセルされた。
	/// </summary>
	Canceled,

	/// <summary>
	/// 別の一括逆ジオコーディングが既に実行中のため開始しなかった。
	/// </summary>
	AlreadyInProgress,

	/// <summary>
	/// 地理データベース（<c>geocoding.db</c>）が未配置・破損・アクセス抑止中のため中断した。
	/// </summary>
	DatabaseUnavailable,

	/// <summary>
	/// 例外により失敗した。
	/// </summary>
	Failed,
}

/// <summary>
/// 一括逆ジオコーディングの実行結果です。
/// </summary>
/// <param name="Status">終了ステータス。</param>
/// <param name="TotalCount">対象となった座標の総数。</param>
/// <param name="ProcessedCount">データベースへ反映済みの座標数。</param>
/// <param name="ResolvedCount">住所が解決できた座標数。</param>
/// <param name="NoMatchCount">該当する行政区画が見つからなかった座標数（不正座標を含む）。</param>
public sealed record BatchReverseGeocodingResult(
	BatchReverseGeocodingStatus Status,
	int TotalCount = 0,
	int ProcessedCount = 0,
	int ResolvedCount = 0,
	int NoMatchCount = 0);