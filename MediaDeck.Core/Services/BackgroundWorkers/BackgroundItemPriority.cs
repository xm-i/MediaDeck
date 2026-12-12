namespace MediaDeck.Core.Services.BackgroundWorkers;

/// <summary>
/// 1 つのワーカー（レーン）の中での、投入された項目ごとの優先度です。
/// 値が小さいほど先に処理します。同じ優先度の項目は投入順に処理します。
/// </summary>
/// <remarks>
/// レーン同士の優先度（<see cref="BackgroundWorkPriority"/>）とは別のものです。
/// レーン同士の優先度は「どのレーンを動かすか」、こちらは「レーンの中でどの項目を先に処理するか」を決めます。
/// </remarks>
public enum BackgroundItemPriority {
	/// <summary>
	/// ユーザーの操作に直結する項目（ファイル変更の反映など）。最優先で処理する。
	/// </summary>
	Interactive = 0,

	/// <summary>
	/// 通常の項目（既定）。
	/// </summary>
	Normal = 1,

	/// <summary>
	/// 大量に投入される項目（フォルダーの一括スキャンなど）。他の項目が無いときに処理する。
	/// </summary>
	Bulk = 2,
}