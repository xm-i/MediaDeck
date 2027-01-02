using GenJsonConfig.Attributes;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Stores.State.Model;

namespace MediaDeck.Composition.Stores.Config.Model;

/// <summary>
/// UI操作・表示に関する設定モデル
/// </summary>
[Inject(InjectServiceLifetime.Singleton)]
[GenerateJsonConfigDto]
public class UiConfigModel {
	/// <summary>
	/// タブに閉じるボタンを表示するかどうか
	/// </summary>
	public ReactiveProperty<bool> ShowTabCloseButton {
		get;
	} = new(true);

	/// <summary>
	/// 並べ替えのボタンを検索バーに表示するかどうか（左ペインに開いているときも表示する）
	/// </summary>
	public ReactiveProperty<bool> ShowSortInSearchBar {
		get;
	} = new(false);

	/// <summary>
	/// グループのボタンを検索バーに表示するかどうか（左ペインに開いているときも表示する）
	/// </summary>
	public ReactiveProperty<bool> ShowGroupInSearchBar {
		get;
	} = new(false);

	/// <summary>
	/// フィルターのボタンを検索バーに表示するかどうか（左ペインに開いているときも表示する）
	/// </summary>
	public ReactiveProperty<bool> ShowFilterInSearchBar {
		get;
	} = new(false);

	/// <summary>
	/// グリッドを切り替えボタンに出すかどうか。リストも隠している場合は、この値にかかわらず出す（<see cref="IsViewerVisible"/>）
	/// </summary>
	public ReactiveProperty<bool> ShowWrapViewer {
		get;
	} = new(true);

	/// <summary>
	/// リストを切り替えボタンに出すかどうか
	/// </summary>
	public ReactiveProperty<bool> ShowListViewer {
		get;
	} = new(true);

	/// <summary>
	/// 詳細を切り替えボタンに出すかどうか
	/// </summary>
	public ReactiveProperty<bool> ShowDetailViewer {
		get;
	} = new(true);

	/// <summary>
	/// 地図を切り替えボタンに出すかどうか
	/// </summary>
	public ReactiveProperty<bool> ShowMapViewer {
		get;
	} = new(true);

	/// <summary>
	/// 地図ビューで表示する地図タイルの種類（定義にない番号は、OpenStreetMap 標準と同じに扱う）
	/// </summary>
	public ReactiveProperty<MapStyle> MapStyle {
		get;
	} = new(Enum.MapStyle.OsmStandard);

	/// <summary>
	/// カレンダーを切り替えボタンに出すかどうか
	/// </summary>
	public ReactiveProperty<bool> ShowCalendarViewer {
		get;
	} = new(true);

	/// <summary>
	/// ファイルを開いた履歴を記録するかどうか（false にしても、それまでの記録は残る）
	/// </summary>
	public ReactiveProperty<bool> RecordViewHistory {
		get;
	} = new(true);

	/// <summary>
	/// 内蔵プレイヤーで、前回やめた位置の続きから動画を再生するかどうか（false の場合は位置の記録もしない）
	/// </summary>
	public ReactiveProperty<bool> ResumeVideoPlayback {
		get;
	} = new(true);

	/// <summary>
	/// 詳細ビューアと内部ビューアで、動画を最後まで再生したあとの動き（定義にない番号は、何もしない場合と同じに扱う）
	/// </summary>
	public ReactiveProperty<VideoEndAction> VideoEndAction {
		get;
	} = new(Enum.VideoEndAction.None);

	/// <summary>
	/// グリッドで動画のカードにマウスカーソルを載せたとき、音なしのプレビューを再生するかどうか
	/// </summary>
	public ReactiveProperty<bool> VideoHoverPreview {
		get;
	} = new(true);

	/// <summary>
	/// 詳細ビューアと全画面表示で、数字キーで評価を付けたら次のファイルへ進むかどうか
	/// </summary>
	public ReactiveProperty<bool> AdvanceAfterRating {
		get;
	} = new(false);

	/// <summary>
	/// 指定したビューを切り替えボタンに出すかどうかの設定を取得します。
	/// </summary>
	/// <param name="viewerType">ビューの種類。</param>
	/// <returns>表示するかどうかの設定。</returns>
	/// <exception cref="ArgumentOutOfRangeException">設定のない種類を渡した場合。</exception>
	public ReactiveProperty<bool> GetViewerVisibility(ViewerType viewerType) {
		return viewerType switch {
			ViewerType.Wrap => this.ShowWrapViewer,
			ViewerType.List => this.ShowListViewer,
			ViewerType.Detail => this.ShowDetailViewer,
			ViewerType.Map => this.ShowMapViewer,
			ViewerType.Calendar => this.ShowCalendarViewer,
			_ => throw new ArgumentOutOfRangeException(nameof(viewerType), viewerType, null)
		};
	}

	/// <summary>
	/// 指定したビューを使えるかどうかを判定します。
	/// </summary>
	/// <param name="viewerType">ビューの種類。</param>
	/// <returns>使える場合は <c>true</c>。グリッドは、リストも隠している場合にも <c>true</c>（ファイルの一覧を出すビューがなくならないようにするため）。</returns>
	public bool IsViewerVisible(ViewerType viewerType) {
		return this.GetViewerVisibility(viewerType).Value
			|| (viewerType == ViewerType.Wrap && !this.ShowListViewer.Value);
	}

	/// <summary>
	/// ファイルの一覧を出すビューを取得します。「一覧表示」の操作で開くときと、表示中のビューが隠されたときの切り替え先に使います。
	/// </summary>
	/// <returns>グリッド。グリッドを隠している場合はリスト。</returns>
	public ViewerType GetFileListViewer() {
		return this.IsViewerVisible(ViewerType.Wrap) ? ViewerType.Wrap : ViewerType.List;
	}
}