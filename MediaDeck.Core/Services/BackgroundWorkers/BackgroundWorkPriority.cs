namespace MediaDeck.Core.Services.BackgroundWorkers;

/// <summary>
/// バックグラウンドワーカーの優先度です。<see cref="BackgroundWorkPriorityGate"/> と組み合わせて使用します。
/// </summary>
public enum BackgroundWorkPriority {
	/// <summary>
	/// 優先度制御に参加しない（既定）。
	/// </summary>
	Normal,

	/// <summary>
	/// 高優先度。未処理がある間、低優先度のワーカーを待たせる。
	/// ユーザー操作に直結する処理（ファイル登録・メタデータ更新など）に使用する。
	/// </summary>
	High,

	/// <summary>
	/// 低優先度。高優先度のワーカーに未処理がある間は、次の項目に進まずに待つ。
	/// 時間のかかる裏方の処理（ハッシュ計算・起動時の全件走査など）に使用する。
	/// </summary>
	Low,
}