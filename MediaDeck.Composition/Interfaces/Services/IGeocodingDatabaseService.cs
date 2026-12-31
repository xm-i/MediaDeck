using MediaDeck.Common.Base;
using MediaDeck.Composition.Objects;

namespace MediaDeck.Composition.Interfaces.Services;

/// <summary>
/// オフライン逆ジオコーディング用データベース（<c>geocoding.db</c>）のマニフェスト取得・ダウンロード・展開・配置・削除を管理するサービスです。
/// </summary>
public interface IGeocodingDatabaseService : IServiceBase {
	/// <summary>
	/// 現在の処理段階。
	/// </summary>
	public ReadOnlyReactiveProperty<GeocodingDatabaseTransferStage> CurrentStage {
		get;
	}

	/// <summary>
	/// 現在の進捗情報。
	/// </summary>
	public ReadOnlyReactiveProperty<GeocodingDatabaseProgress> Progress {
		get;
	}

	/// <summary>
	/// 直近の失敗理由（失敗していない場合は <see cref="GeocodingDatabaseFailureReason.None"/>）。
	/// </summary>
	public ReadOnlyReactiveProperty<GeocodingDatabaseFailureReason> FailureReason {
		get;
	}

	/// <summary>
	/// 現在ローカルに配置されている地理データベースの情報（未配置または破損時は <see langword="null"/>）。
	/// </summary>
	public ReadOnlyReactiveProperty<InstalledGeocodingDatabaseInfo?> InstalledDatabase {
		get;
	}

	/// <summary>
	/// ローカルに配置されている <c>geocoding.db</c> のメタ情報を再読み込みし、<see cref="InstalledDatabase"/> を更新します。
	/// </summary>
	/// <param name="cancellationToken">キャンセルトークン。</param>
	/// <returns>読み取った情報。未配置または破損時は <see langword="null"/>。</returns>
	public Task<InstalledGeocodingDatabaseInfo?> RefreshInstalledInfoAsync(CancellationToken cancellationToken = default);

	/// <summary>
	/// 配布サーバーからマニフェストを取得して検証します。
	/// </summary>
	/// <param name="cancellationToken">キャンセルトークン。</param>
	/// <returns>取得結果。</returns>
	public Task<GeocodingManifestFetchResult> FetchManifestAsync(CancellationToken cancellationToken = default);

	/// <summary>
	/// 指定したパック情報を元にデータベースをダウンロード・検証・展開し、<c>geocoding.db</c> へ配置します。
	/// </summary>
	/// <param name="pack">インストールするパック情報。</param>
	/// <param name="progress">進捗通知先。</param>
	/// <param name="cancellationToken">キャンセルトークン。</param>
	/// <returns>インストール結果。</returns>
	public Task<GeocodingDatabaseInstallResult> DownloadAndInstallPackAsync(
		GeocodingPackInfo pack,
		IProgress<GeocodingDatabaseProgress>? progress = null,
		CancellationToken cancellationToken = default);

	/// <summary>
	/// マニフェストを取得し、指定したパック識別子のデータベースをダウンロード・検証・展開して <c>geocoding.db</c> へ配置します。
	/// </summary>
	/// <param name="packId">パック識別子（例: <c>world-standard</c>）。</param>
	/// <param name="progress">進捗通知先。</param>
	/// <param name="cancellationToken">キャンセルトークン。</param>
	/// <returns>インストール結果。</returns>
	public Task<GeocodingDatabaseInstallResult> DownloadAndInstallPackAsync(
		string packId,
		IProgress<GeocodingDatabaseProgress>? progress = null,
		CancellationToken cancellationToken = default);

	/// <summary>
	/// ローカルに配置されている <c>geocoding.db</c>（および関連する WAL/SHM ファイル）を削除します。
	/// 別のダウンロードまたは削除処理が進行中の場合は削除せず <see langword="false"/> を返します。
	/// </summary>
	/// <param name="cancellationToken">キャンセルトークン。</param>
	/// <returns>削除処理を完了した場合は <see langword="true"/>、別処理が進行中の場合は <see langword="false"/>。</returns>
	public Task<bool> DeleteInstalledDatabaseAsync(CancellationToken cancellationToken = default);

	/// <summary>
	/// 実行中のダウンロード・展開処理をキャンセルします。
	/// </summary>
	public void CancelDownload();
}