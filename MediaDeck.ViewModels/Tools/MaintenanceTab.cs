namespace MediaDeck.ViewModels.Tools;

/// <summary>
/// メンテナンス画面のタブ。並び順は、この定義の順になる。
/// タブの名前は、リソースの <c>Maintenance_Tab_{名前}</c> から取得する。
/// </summary>
public enum MaintenanceTab {
	/// <summary>
	/// データベースのバックアップと復元
	/// </summary>
	Backup,

	/// <summary>
	/// 閲覧履歴の消去
	/// </summary>
	ViewHistory,

	/// <summary>
	/// 未使用のサムネイルの削除
	/// </summary>
	Thumbnail,

	/// <summary>
	/// 地理データベースの管理と一括逆ジオコーディング
	/// </summary>
	Geocoding,
}