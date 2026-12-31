using MediaDeck.Common.Base;
using MediaDeck.Common.Extensions;
using MediaDeck.Composition.Interfaces;
using MediaDeck.Core.Primitives;

namespace MediaDeck.ViewModels.Tools;

/// <summary>
/// メンテナンス画面の ViewModel。手入れの種類ごとのタブと、それぞれの中身を持ちます。
/// </summary>
[Inject(InjectServiceLifetime.Transient)]
public class MaintenanceWindowViewModel : ViewModelBase {
	/// <summary>
	/// <see cref="MaintenanceWindowViewModel"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="backups">データベースのバックアップの ViewModel。</param>
	/// <param name="viewHistory">閲覧履歴の消去の ViewModel。</param>
	/// <param name="unusedThumbnail">未使用のサムネイルの削除の ViewModel。</param>
	/// <param name="geocoding">地理データの管理と一括逆ジオコーディングの ViewModel。</param>
	/// <param name="stringProvider">文字列リソース。</param>
	public MaintenanceWindowViewModel(
		DatabaseBackupsViewModel backups,
		ViewHistoryMaintenanceViewModel viewHistory,
		UnusedThumbnailMaintenanceViewModel unusedThumbnail,
		GeocodingMaintenanceViewModel geocoding,
		IStringProvider stringProvider) {
		this.Backups = backups.AddTo(this.CompositeDisposable);
		this.ViewHistory = viewHistory.AddTo(this.CompositeDisposable);
		this.UnusedThumbnail = unusedThumbnail.AddTo(this.CompositeDisposable);
		this.Geocoding = geocoding.AddTo(this.CompositeDisposable);
		this.Tabs = Enum.GetValues<MaintenanceTab>()
			.Select(x => new DisplayObject<MaintenanceTab>(stringProvider.GetString($"Maintenance_Tab_{x}"), x))
			.ToArray();
		this.CurrentTab = new BindableReactiveProperty<MaintenanceTab>(MaintenanceTab.Backup).AddTo(this.CompositeDisposable);
		this.SelectedTab = this.CurrentTab.ToTwoWayBindableReactiveProperty<MaintenanceTab, DisplayObject<MaintenanceTab>?>(
			tab => this.Tabs.First(x => x.Value == tab),
			// タブの切り替えの部品は、表示されるときに選択をいったん外して戻す。外れても、表示中のタブは変えない
			item => item?.Value ?? this.CurrentTab.Value,
			this.Tabs[0],
			this.CompositeDisposable);
		// 地理データタブを初回表示したときだけローカルの導入状況と座標件数を読み込む（外部通信はしない）
		this.CurrentTab
			.Where(x => x == MaintenanceTab.Geocoding)
			.Take(1)
			.SubscribeAwait(async (_, ct) => await this.Geocoding.RefreshLocalStateAsync(ct), AwaitOperation.Drop)
			.AddTo(this.CompositeDisposable);
	}

	/// <summary>
	/// タブの一覧を取得します。
	/// </summary>
	public IReadOnlyList<DisplayObject<MaintenanceTab>> Tabs {
		get;
	}

	/// <summary>
	/// タブの切り替えの部品で選択されている項目を取得します。
	/// </summary>
	public BindableReactiveProperty<DisplayObject<MaintenanceTab>?> SelectedTab {
		get;
	}

	/// <summary>
	/// 表示中のタブを取得します。
	/// </summary>
	public BindableReactiveProperty<MaintenanceTab> CurrentTab {
		get;
	}

	/// <summary>
	/// データベースのバックアップの ViewModel を取得します。
	/// </summary>
	public DatabaseBackupsViewModel Backups {
		get;
	}

	/// <summary>
	/// 閲覧履歴の消去の ViewModel を取得します。
	/// </summary>
	public ViewHistoryMaintenanceViewModel ViewHistory {
		get;
	}

	/// <summary>
	/// 未使用のサムネイルの削除の ViewModel を取得します。
	/// </summary>
	public UnusedThumbnailMaintenanceViewModel UnusedThumbnail {
		get;
	}

	/// <summary>
	/// 地理データの管理と一括逆ジオコーディングの ViewModel を取得します。
	/// </summary>
	public GeocodingMaintenanceViewModel Geocoding {
		get;
	}

	/// <summary>
	/// 指定したタブに切り替えます。ほかの画面から、目的のタブを開くときに使います。
	/// </summary>
	/// <param name="tab">表示するタブ。</param>
	public void SelectTab(MaintenanceTab tab) {
		this.CurrentTab.Value = tab;
	}
}