using MediaDeck.Common.Base;

namespace MediaDeck.Composition.Interfaces.Services;

/// <summary>
/// 逆ジオコーディングで解決された 1 階層分の住所要素を表します。
/// </summary>
/// <param name="Type">行政区画の種別（例: <c>country</c>, <c>region</c>, <c>locality</c>）。</param>
/// <param name="Name">表示言語で解決された名称。</param>
public sealed record ReverseGeocodingAddress(string Type, string Name);

/// <summary>
/// 逆ジオコーディングの検索結果を表します。
/// </summary>
/// <param name="DisplayName">結合された表示名。該当なしの場合は <see langword="null"/>。</param>
/// <param name="Addresses">広域から詳細の順に並んだ住所階層。</param>
/// <param name="IsFallback">ポリゴン直接ヒットではなく近傍代表点へのフォールバック結果か否か。</param>
public sealed record ReverseGeocodingResult(
	string? DisplayName,
	IReadOnlyList<ReverseGeocodingAddress> Addresses,
	bool IsFallback);

/// <summary>
/// ローカルの地理データベース（<c>geocoding.db</c>）を使って緯度・経度から住所を解決するサービスです。
/// </summary>
public interface IReverseGeocodingService : IServiceBase {
	/// <summary>
	/// 指定した座標を逆ジオコーディングします。
	/// </summary>
	/// <remarks>
	/// 地理データベースが未配置または読み込みできない場合は例外を投げず <see langword="null"/> を返します。
	/// データベースは利用できたが該当する行政区画が存在しない場合は、空の <see cref="ReverseGeocodingResult"/>（<c>DisplayName = null</c>）を返します。
	/// </remarks>
	/// <param name="latitude">緯度（-90〜90）。</param>
	/// <param name="longitude">経度。</param>
	/// <param name="languageTag">解決する言語タグ（BCP-47）。省略時は現在の UI 言語を使用します。</param>
	/// <param name="cancellationToken">キャンセルトークン。</param>
	/// <returns>検索結果。地理データベースが利用できない場合や座標が不正な場合は <see langword="null"/>。</returns>
	public Task<ReverseGeocodingResult?> ReverseGeocodeAsync(
		double latitude,
		double longitude,
		string? languageTag = null,
		CancellationToken cancellationToken = default);

	/// <summary>
	/// 開いている地理データベースの接続を解放し、ファイルの差し替え・削除を行える状態にします。
	/// </summary>
	public void ReleaseDatabaseConnection();

	/// <summary>
	/// 地理データベースへのアクセスを一時的に抑止し、既存の接続を解放します。
	/// 返された <see cref="IDisposable"/> を破棄するまで、並行する検索要求による再オープンは行われません。
	/// </summary>
	/// <returns>アクセス抑止を解除する <see cref="IDisposable"/>。</returns>
	public IDisposable SuspendDatabaseAccess();
}