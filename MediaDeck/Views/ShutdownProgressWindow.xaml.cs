using MediaDeck.Composition.Interfaces;
using MediaDeck.Core.Stores.Config;
using MediaDeck.Views.Helpers;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;

namespace MediaDeck.Views;

/// <summary>
/// 終了処理に時間がかかっているときに表示する、操作できない小さなウィンドウ。
/// </summary>
public sealed partial class ShutdownProgressWindow : Window {
	private const int WindowWidth = 400;
	private const int WindowHeight = 120;

	private readonly CompositeDisposable _disposable = new();

	/// <summary>
	/// <see cref="ShutdownProgressWindow"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="configStore">設定ストア</param>
	/// <param name="stringProvider">文字列プロバイダー</param>
	/// <param name="owner">中央に重ねて表示するウィンドウ。無い場合は画面の中央に表示する</param>
	public ShutdownProgressWindow(IConfigStore configStore, IStringProvider stringProvider, Window? owner) {
		this.InitializeComponent();
		ThemeHelper.BindTheme(this, configStore, this._disposable);
		this.Title = stringProvider.GetString("App_Title");

		if (this.AppWindow.Presenter is OverlappedPresenter presenter) {
			presenter.IsResizable = false;
			presenter.IsMaximizable = false;
			presenter.IsMinimizable = false;
			presenter.IsAlwaysOnTop = true;
			presenter.SetBorderAndTitleBar(true, false);
		}

		this.PlaceAtCenter(owner);
		this.Closed += (_, _) => this._disposable.Dispose();
	}

	/// <summary>
	/// 表示先の拡大率に合わせた大きさで、指定したウィンドウ（無い場合は画面）の中央に配置します。
	/// </summary>
	/// <param name="owner">基準にするウィンドウ</param>
	private void PlaceAtCenter(Window? owner) {
		var scale = owner?.Content?.XamlRoot?.RasterizationScale ?? 1.0;
		var width = (int)(WindowWidth * scale);
		var height = (int)(WindowHeight * scale);
		var isOwnerVisible = owner?.AppWindow.Presenter is not OverlappedPresenter { State: OverlappedPresenterState.Minimized };
		var area = (owner != null && isOwnerVisible)
			? new Windows.Graphics.RectInt32(owner.AppWindow.Position.X, owner.AppWindow.Position.Y, owner.AppWindow.Size.Width, owner.AppWindow.Size.Height)
			: DisplayArea.GetFromWindowId(this.AppWindow.Id, DisplayAreaFallback.Primary).WorkArea;
		this.AppWindow.MoveAndResize(new(
			area.X + ((area.Width - width) / 2),
			area.Y + ((area.Height - height) / 2),
			width,
			height));
	}
}