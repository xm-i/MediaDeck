using MediaDeck.Common.Base;
using MediaDeck.Common.Extensions;
using MediaDeck.Composition.Interfaces;
using MediaDeck.Composition.Stores.State.Model;
using MediaDeck.ViewModels.Panes.ViewerPanes;

namespace MediaDeck.ViewModels.Panes.StatusPanes;

/// <summary>
/// ステータスバーの情報を管理するViewModel
/// </summary>
[Inject(InjectServiceLifetime.Scoped)]
public class StatusBarViewModel : ViewModelBase {
	/// <summary>
	/// メディアライブラリのViewModel
	/// </summary>
	public MediaContentLibraryViewModel MediaContentLibrary {
		get;
	}

	/// <summary>
	/// バックグラウンドタスク表示ViewModel
	/// </summary>
	public BackgroundTasksViewModel BackgroundTasks {
		get;
	}

	/// <summary>
	/// エラー件数バッジのViewModel
	/// </summary>
	public LogErrorIndicatorViewModel LogErrorIndicator {
		get;
	}

	/// <summary>
	/// 選択中のファイルの情報のViewModel
	/// </summary>
	public SelectedFileInfoViewModel SelectedFileInfo {
		get;
	}

	/// <summary>
	/// アイテムの表示サイズ
	/// </summary>
	public BindableReactiveProperty<int> ItemSize {
		get;
	}

	/// <summary>
	/// 表示モード切り替え用のViewModel
	/// </summary>
	public ViewerSelectorViewModel ViewerSelector {
		get;
	}

	/// <summary>
	/// サムネイル上オーバーレイ表示
	/// </summary>
	public BindableReactiveProperty<bool> ShowOverlay {
		get;
	}

	/// <summary>
	/// 情報エリア表示
	/// </summary>
	public BindableReactiveProperty<bool> ShowInfo {
		get;
	}

	/// <summary>
	/// OverlayおよびInfoの表示切り替えが可能かどうか（WrapViewerが選択されているかどうか）
	/// </summary>
	public BindableReactiveProperty<bool> CanToggleOverlayAndInfo {
		get;
	}

	/// <summary>
	/// 件数の表示文字列（例: 7,941 件、読み込み途中は 1,000 / 7,941 件、検索中は 検索中… / 1,000 件（検索中…））
	/// </summary>
	public BindableReactiveProperty<string> ItemCountText {
		get;
	}

	/// <summary>
	/// 件数表示のツールチップ（検索にかかった時間。未計測のときは null）
	/// </summary>
	public BindableReactiveProperty<string?> ItemCountToolTip {
		get;
	}

	/// <summary>
	/// アイテムのサイズを拡大するコマンド
	/// </summary>
	public ReactiveCommand<Unit> ZoomInCommand {
		get;
	}

	/// <summary>
	/// アイテムのサイズを縮小するコマンド
	/// </summary>
	public ReactiveCommand<Unit> ZoomOutCommand {
		get;
	}

	/// <summary>
	/// コンストラクタ
	/// </summary>
	/// <param name="mediaContentLibrary">メディアライブラリのViewModel</param>
	/// <param name="viewerSelector">表示モード切り替え用のViewModel</param>
	/// <param name="backgroundTasks">バックグラウンドタスク表示ViewModel</param>
	/// <param name="logErrorIndicator">エラー件数バッジのViewModel</param>
	/// <param name="selectedFileInfo">選択中のファイルの情報のViewModel</param>
	/// <param name="tabState">タブの状態モデル</param>
	/// <param name="stringProvider">文字列リソースプロバイダー</param>
	public StatusBarViewModel(MediaContentLibraryViewModel mediaContentLibrary, ViewerSelectorViewModel viewerSelector, BackgroundTasksViewModel backgroundTasks, LogErrorIndicatorViewModel logErrorIndicator, SelectedFileInfoViewModel selectedFileInfo, TabStateModel tabState, IStringProvider stringProvider) {
		this.MediaContentLibrary = mediaContentLibrary;
		this.ViewerSelector = viewerSelector;
		this.BackgroundTasks = backgroundTasks;
		this.LogErrorIndicator = logErrorIndicator;
		this.SelectedFileInfo = selectedFileInfo;

		// 複数選択時は個別ファイルの変更を受け取らないため、一括再解析などで変わった合計サイズは、まとまりが終わったときに作り直す
		mediaContentLibrary.BatchUpdated
			.Subscribe(_ => selectedFileInfo.Refresh())
			.AddTo(this.CompositeDisposable);

		// タブを開いてから最初の検索が始まるまでは、まだ 0 件と決まっていないため、検索中として扱う
		var isSearching = mediaContentLibrary.IsSearching.SkipWhile(x => !x).Prepend(true);
		this.ItemCountText = mediaContentLibrary.LoadedCount
			.CombineLatest(mediaContentLibrary.TotalCount, isSearching, (loaded, total, searching) => FormatItemCount(stringProvider, loaded, total, searching))
			.ToBindableReactiveProperty(FormatItemCount(stringProvider, mediaContentLibrary.LoadedCount.Value, mediaContentLibrary.TotalCount.Value, true))
			.AddTo(this.CompositeDisposable);
		this.ItemCountToolTip = mediaContentLibrary.SearchElapsedMilliseconds
			.Select(elapsed => FormatSearchTime(stringProvider, elapsed))
			.ToBindableReactiveProperty(FormatSearchTime(stringProvider, mediaContentLibrary.SearchElapsedMilliseconds.Value))
			.AddTo(this.CompositeDisposable);

		// StateのItemSizeと双方向に同期するプロパティを作成
		this.ItemSize = tabState.ViewerState.ItemSize
			.ToTwoWayBindableReactiveProperty(tabState.ViewerState.ItemSize.Value, this.CompositeDisposable)
			.AddTo(this.CompositeDisposable);

		this.ZoomInCommand = new ReactiveCommand<Unit>(_ => {
			this.ItemSize.Value = Math.Min(ViewerPaneViewModelBase.MaxItemSize, this.ItemSize.Value + 10);
		}).AddTo(this.CompositeDisposable);

		this.ZoomOutCommand = new ReactiveCommand<Unit>(_ => {
			this.ItemSize.Value = Math.Max(ViewerPaneViewModelBase.MinItemSize, this.ItemSize.Value - 10);
		}).AddTo(this.CompositeDisposable);

		this.ShowOverlay = tabState.ViewerState.ShowOverlay
			.ToTwoWayBindableReactiveProperty(tabState.ViewerState.ShowOverlay.Value, this.CompositeDisposable)
			.AddTo(this.CompositeDisposable);

		this.ShowInfo = tabState.ViewerState.ShowInfo
			.ToTwoWayBindableReactiveProperty(tabState.ViewerState.ShowInfo.Value, this.CompositeDisposable)
			.AddTo(this.CompositeDisposable);

		this.CanToggleOverlayAndInfo = tabState.ViewerState.ActiveViewer
			.Select(x => x == ViewerType.Wrap)
			.ToBindableReactiveProperty(tabState.ViewerState.ActiveViewer.Value == ViewerType.Wrap)
			.AddTo(this.CompositeDisposable);
	}

	/// <summary>
	/// 件数の表示文字列を作ります。検索中は検索中表示、すべて読み込み済みなら総数だけ、読み込み途中なら「読み込み済み / 総数」にします。
	/// </summary>
	/// <param name="stringProvider">文字列リソースプロバイダー</param>
	/// <param name="loaded">読み込み済みの件数</param>
	/// <param name="total">総数（未確定のときは null）</param>
	/// <param name="isSearching">初回検索を実行中かどうか</param>
	/// <returns>表示文字列</returns>
	private static string FormatItemCount(IStringProvider stringProvider, int loaded, int? total, bool isSearching) {
		if (isSearching && total is null) {
			return loaded == 0
				? stringProvider.GetString("StatusBar_Searching")
				: stringProvider.GetPluralString("StatusBar_SearchingItemCountFormat", loaded, $"{loaded:#,0}");
		}
		if (total is not { } totalCount || loaded >= totalCount) {
			var count = total ?? loaded;
			return stringProvider.GetPluralString("StatusBar_ItemCountFormat", count, $"{count:#,0}");
		}
		return stringProvider.GetPluralString("StatusBar_PartialItemCountFormat", totalCount, $"{loaded:#,0}", $"{totalCount:#,0}");
	}

	/// <summary>
	/// 検索時間のツールチップ文字列を作ります。
	/// </summary>
	/// <param name="stringProvider">文字列リソースプロバイダー</param>
	/// <param name="elapsedMilliseconds">検索にかかった時間（ミリ秒）。未計測のときは null</param>
	/// <returns>ツールチップ文字列。未計測のときは null</returns>
	private static string? FormatSearchTime(IStringProvider stringProvider, long? elapsedMilliseconds) {
		return elapsedMilliseconds is { } elapsed
			? stringProvider.GetString("StatusBar_SearchTimeFormat", $"{elapsed:#,0}")
			: null;
	}
}