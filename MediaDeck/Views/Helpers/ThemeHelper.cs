using MediaDeck.Composition.Enum;
using MediaDeck.Core.Stores.Config;
using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;
using Windows.UI;
using Windows.UI.ViewManagement;

namespace MediaDeck.Views.Helpers;

/// <summary>
/// ウィンドウのテーマ管理を補助するヘルパークラス。
/// </summary>
public static class ThemeHelper {
	/// <summary>
	/// ウィンドウに対してIConfigStoreのテーマ設定をバインドします。
	/// </summary>
	/// <param name="window">対象のウィンドウ</param>
	/// <param name="configStore">設定ストア</param>
	/// <param name="disposable">購読管理用のCompositeDisposable</param>
	public static void BindTheme(Window window, IConfigStore configStore, CompositeDisposable disposable) {
		var environmentConfig = configStore.Config.EnvironmentConfig;
		AppAccentColor? appliedAccentColor = null;
		environmentConfig.Theme
			.CombineLatest(environmentConfig.SystemBackdrop, environmentConfig.AccentColor, (theme, backdrop, accentColor) => new {
				Theme = theme,
				Backdrop = backdrop,
				AccentColor = accentColor,
			})
			.Subscribe(x => {
				var targetTheme = x.Theme switch {
					AppTheme.Light => ElementTheme.Light,
					AppTheme.Dark => ElementTheme.Dark,
					_ => ElementTheme.Default,
				};

				var accentChanged = AccentColorHelper.Apply(x.AccentColor);
				if (window.Content is FrameworkElement fe) {
					if (accentChanged || (appliedAccentColor.HasValue && appliedAccentColor != x.AccentColor)) {
						RefreshThemeResources(fe);
					}
					appliedAccentColor = x.AccentColor;
					fe.RequestedTheme = targetTheme;
				}

				window.SystemBackdrop = CreateSystemBackdrop(x.Backdrop);
				UpdateTitleBarColors(window, targetTheme);
			})
			.AddTo(disposable);

		// 「システムに合わせる」のときは、Windows のライト・ダークの切り替えでも画面の色が変わるため、ボタンの色を合わせ直す
		if (window.Content is FrameworkElement root) {
			void OnActualThemeChanged(FrameworkElement sender, object args) {
				UpdateTitleBarColors(window, sender.ActualTheme);
			}

			root.ActualThemeChanged += OnActualThemeChanged;
			Disposable.Create(() => root.ActualThemeChanged -= OnActualThemeChanged).AddTo(disposable);
		}
	}

	/// <summary>
	/// テーマを一度反転させて、要素ツリーの ThemeResource を引き直させます。
	/// </summary>
	/// <remarks>
	/// アクセント色のリソースを書き換えただけでは、既に解決済みのブラシは更新されないため。
	/// 呼び出し後に本来の RequestedTheme を設定し直すこと。
	/// </remarks>
	/// <param name="element">対象のルート要素</param>
	private static void RefreshThemeResources(FrameworkElement element) {
		element.RequestedTheme = element.ActualTheme == ElementTheme.Dark ? ElementTheme.Light : ElementTheme.Dark;
	}

	private static SystemBackdrop? CreateSystemBackdrop(AppSystemBackdrop backdrop) {
		return backdrop switch {
			AppSystemBackdrop.Mica => new MicaBackdrop(),
			AppSystemBackdrop.Acrylic => new DesktopAcrylicBackdrop(),
			_ => null,
		};
	}

	/// <summary>
	/// 最小化・最大化・閉じるボタンの色を、テーマに合わせて設定します。
	/// </summary>
	/// <param name="window">対象のウィンドウ</param>
	/// <param name="theme">ウィンドウのテーマ。<see cref="ElementTheme.Default"/> の場合は、ウィンドウの実際のテーマに合わせる</param>
	private static void UpdateTitleBarColors(Window window, ElementTheme theme) {
		var titleBar = window.AppWindow.TitleBar;
		if (new AccessibilitySettings().HighContrast) {
			// ハイコントラストでは固定色を設定すると背景と同化してボタンが見えなくなるため、システムの配色に任せる
			titleBar.ButtonForegroundColor = null;
			titleBar.ButtonHoverForegroundColor = null;
			titleBar.ButtonPressedForegroundColor = null;
			titleBar.ButtonInactiveForegroundColor = null;
			titleBar.ButtonHoverBackgroundColor = null;
			titleBar.ButtonPressedBackgroundColor = null;
			titleBar.ButtonBackgroundColor = null;
			titleBar.ButtonInactiveBackgroundColor = null;
			return;
		}
		var actualTheme = theme;
		if (actualTheme == ElementTheme.Default && window.Content is FrameworkElement root) {
			actualTheme = root.ActualTheme;
		}

		if (actualTheme == ElementTheme.Dark) {
			titleBar.ButtonForegroundColor = Colors.White;
			titleBar.ButtonHoverForegroundColor = Colors.White;
			titleBar.ButtonPressedForegroundColor = Colors.White;
			titleBar.ButtonInactiveForegroundColor = Colors.Gray;

			// ダークテーマ用の控えめなホバー/プレス色
			titleBar.ButtonHoverBackgroundColor = Color.FromArgb(20, 255, 255, 255);
			titleBar.ButtonPressedBackgroundColor = Color.FromArgb(40, 255, 255, 255);
		} else {
			titleBar.ButtonForegroundColor = Colors.Black;
			titleBar.ButtonHoverForegroundColor = Colors.Black;
			titleBar.ButtonPressedForegroundColor = Colors.Black;
			titleBar.ButtonInactiveForegroundColor = Colors.DarkGray;

			// ライトテーマ用の控えめなホバー/プレス色
			titleBar.ButtonHoverBackgroundColor = Color.FromArgb(15, 0, 0, 0);
			titleBar.ButtonPressedBackgroundColor = Color.FromArgb(30, 0, 0, 0);
		}

		// 通常時と非アクティブ時は透明
		titleBar.ButtonBackgroundColor = Colors.Transparent;
		titleBar.ButtonInactiveBackgroundColor = Colors.Transparent;
	}

	/// <summary>
	/// FrameworkElementに対してIConfigStoreのテーマ設定をバインドします。
	/// </summary>
	/// <param name="element">対象の要素</param>
	/// <param name="configStore">設定ストア</param>
	/// <param name="disposable">購読管理用のCompositeDisposable</param>
	public static void BindTheme(FrameworkElement element, IConfigStore configStore, CompositeDisposable disposable) {
		configStore.Config.EnvironmentConfig.Theme
			.Subscribe(theme => {
				element.RequestedTheme = theme switch {
					AppTheme.Light => ElementTheme.Light,
					AppTheme.Dark => ElementTheme.Dark,
					_ => ElementTheme.Default,
				};
			})
			.AddTo(disposable);
	}

	/// <summary>
	/// ContentDialogに対してIConfigStoreのテーマ設定をバインドします。
	/// </summary>
	/// <param name="dialog">対象のダイアログ</param>
	/// <param name="configStore">設定ストア</param>
	/// <param name="disposable">購読管理用のCompositeDisposable</param>
	public static void BindTheme(Microsoft.UI.Xaml.Controls.ContentDialog dialog, IConfigStore configStore, CompositeDisposable disposable) {
		configStore.Config.EnvironmentConfig.Theme
			.Subscribe(theme => {
				dialog.RequestedTheme = theme switch {
					AppTheme.Light => ElementTheme.Light,
					AppTheme.Dark => ElementTheme.Dark,
					_ => ElementTheme.Default,
				};
			})
			.AddTo(disposable);
	}
}