namespace MediaDeck.Composition.Database;

/// <summary>
/// データベースへの問い合わせの大きさの上限。
/// </summary>
public static class DatabaseQueryLimits {
	/// <summary>
	/// 一度の問い合わせで指定する ID の件数。
	/// </summary>
	/// <remarks>
	/// ID の一覧は 1 件ごとに SQL の変数になり、SQLite の変数の上限（32,766 個）を超えると失敗します。
	/// 件数の決まっていない一覧で絞り込むときは、この件数ごとに分けて問い合わせます。
	/// </remarks>
	public const int IdChunkSize = 500;
}