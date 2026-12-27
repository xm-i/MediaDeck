using MediaDeck.Common.Base;
using MediaDeck.Common.Utilities;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces;
using MediaDeck.Composition.Interfaces.Services;
using MediaDeck.Composition.Stores.Config.Model;

namespace MediaDeck.ViewModels.Preferences.Config;

[Inject(InjectServiceLifetime.Transient)]
public class EnvironmentConfigPageViewModel : ViewModelBase, IConfigPageViewModel {
	/// <summary>
	/// ページ名
	/// </summary>
	public string PageName {
		get;
	}

	/// <summary>
	/// ページのアイコン（Segoe Fluent Icons のグリフ文字）
	/// </summary>
	public string PageIconGlyph {
		get;
	} = "\uE770"; // System icon

	/// <summary>
	/// ページの説明
	/// </summary>
	public string PageDescription {
		get;
	}

	/// <summary>
	/// テーマ選択肢
	/// </summary>
	public ThemeOption[] ThemeOptions {
		get;
	}

	/// <summary>
	/// バックドロップ選択肢
	/// </summary>
	public SystemBackdropOption[] SystemBackdropOptions {
		get;
	}

	/// <summary>
	/// アクセント色選択肢
	/// </summary>
	public AccentColorOption[] AccentColorOptions {
		get;
	}

	/// <summary>
	/// 選択中のテーマ
	/// </summary>
	public BindableReactiveProperty<ThemeOption> SelectedTheme {
		get;
	}

	/// <summary>
	/// 選択中のバックドロップ
	/// </summary>
	public BindableReactiveProperty<SystemBackdropOption> SelectedSystemBackdrop {
		get;
	}

	/// <summary>
	/// 選択中のアクセント色
	/// </summary>
	public BindableReactiveProperty<AccentColorOption> SelectedAccentColor {
		get;
	}

	/// <summary>
	/// アプリケーションデータフォルダのパス
	/// </summary>
	public string AppDataDirectoryPath {
		get;
	}

	/// <summary>
	/// アプリ内での更新確認に対応しているかどうか（Unpackaged版およびStore版ともに true）
	/// </summary>
	public bool IsUpdateCheckSupported {
		get;
	}

	/// <summary>
	/// 起動時に新しいバージョンを自動確認するかどうか
	/// </summary>
	public BindableReactiveProperty<bool> CheckForUpdatesOnStartup {
		get;
	}

	/// <summary>
	/// アプリケーションデータフォルダをエクスプローラーで開くコマンド
	/// </summary>
	public ReactiveCommand OpenAppDataDirectoryCommand {
		get;
	}

	public EnvironmentConfigPageViewModel(
		EnvironmentConfigModel environmentConfig,
		IStringProvider stringProvider,
		IAppPathProvider appPathProvider) {
		this.PageName = stringProvider.GetString("Config_Environment_Name");
		this.PageDescription = stringProvider.GetString("Config_Environment_Description");

		this.ThemeOptions = [
			new ThemeOption { Theme = AppTheme.Default, DisplayName = stringProvider.GetString("Config_Environment_Theme_Default") },
			new ThemeOption { Theme = AppTheme.Light, DisplayName = stringProvider.GetString("Config_Environment_Theme_Light") },
			new ThemeOption { Theme = AppTheme.Dark, DisplayName = stringProvider.GetString("Config_Environment_Theme_Dark") },
		];

		this.SystemBackdropOptions = [
			new SystemBackdropOption { Backdrop = AppSystemBackdrop.Mica, DisplayName = stringProvider.GetString("Config_Environment_SystemBackdrop_Mica") },
			new SystemBackdropOption { Backdrop = AppSystemBackdrop.Acrylic, DisplayName = stringProvider.GetString("Config_Environment_SystemBackdrop_Acrylic") },
		];

		this.AccentColorOptions = [
			new AccentColorOption { AccentColor = AppAccentColor.System, DisplayName = stringProvider.GetString("Config_Environment_AccentColor_System") },
			new AccentColorOption { AccentColor = AppAccentColor.MutedBlue, DisplayName = stringProvider.GetString("Config_Environment_AccentColor_MutedBlue") },
			new AccentColorOption { AccentColor = AppAccentColor.Slate, DisplayName = stringProvider.GetString("Config_Environment_AccentColor_Slate") },
			new AccentColorOption { AccentColor = AppAccentColor.SageTeal, DisplayName = stringProvider.GetString("Config_Environment_AccentColor_SageTeal") },
			new AccentColorOption { AccentColor = AppAccentColor.SoftIndigo, DisplayName = stringProvider.GetString("Config_Environment_AccentColor_SoftIndigo") },
		];

		var currentTheme = environmentConfig.Theme.Value;
		var initialTheme = Array.Find(this.ThemeOptions, x => x.Theme == currentTheme)
						  ?? this.ThemeOptions[0];

		this.SelectedTheme = new BindableReactiveProperty<ThemeOption>(initialTheme).AddTo(this.CompositeDisposable);

		var currentSystemBackdrop = environmentConfig.SystemBackdrop.Value;
		var initialSystemBackdrop = Array.Find(this.SystemBackdropOptions, x => x.Backdrop == currentSystemBackdrop)
								 ?? this.SystemBackdropOptions[0];

		this.SelectedSystemBackdrop = new BindableReactiveProperty<SystemBackdropOption>(initialSystemBackdrop).AddTo(this.CompositeDisposable);

		var currentAccentColor = environmentConfig.AccentColor.Value;
		var initialAccentColor = Array.Find(this.AccentColorOptions, x => x.AccentColor == currentAccentColor)
							  ?? this.AccentColorOptions[0];

		this.SelectedAccentColor = new BindableReactiveProperty<AccentColorOption>(initialAccentColor).AddTo(this.CompositeDisposable);
		this.AppDataDirectoryPath = appPathProvider.BaseDirectory;
		this.IsUpdateCheckSupported = true;
		this.CheckForUpdatesOnStartup = new BindableReactiveProperty<bool>(environmentConfig.CheckForUpdatesOnStartup.Value)
			.AddTo(this.CompositeDisposable);

		// ViewModel の選択変更を Model に反映（画面側の選択が外れて null が届いても、設定は変えない）
		this.SelectedTheme
			.Where(opt => opt is not null)
			.Subscribe(opt => environmentConfig.Theme.Value = opt.Theme)
			.AddTo(this.CompositeDisposable);

		this.SelectedSystemBackdrop
			.Where(opt => opt is not null)
			.Subscribe(opt => environmentConfig.SystemBackdrop.Value = opt.Backdrop)
			.AddTo(this.CompositeDisposable);

		this.SelectedAccentColor
			.Where(opt => opt is not null)
			.Subscribe(opt => environmentConfig.AccentColor.Value = opt.AccentColor)
			.AddTo(this.CompositeDisposable);

		this.CheckForUpdatesOnStartup
			.Subscribe(value => environmentConfig.CheckForUpdatesOnStartup.Value = value)
			.AddTo(this.CompositeDisposable);

		this.OpenAppDataDirectoryCommand = new ReactiveCommand().AddTo(this.CompositeDisposable);
		this.OpenAppDataDirectoryCommand
			.Subscribe(_ => ShellUtility.ShellExecute(this.AppDataDirectoryPath))
			.AddTo(this.CompositeDisposable);
	}
}

/// <summary>
/// テーマの選択肢
/// </summary>
public sealed class ThemeOption {
	public AppTheme Theme {
		get;
		init;
	}

	public string DisplayName {
		get;
		init;
	} = string.Empty;

	public override string ToString() {
		return this.DisplayName;
	}
}

/// <summary>
/// システムバックドロップの選択肢
/// </summary>
public sealed class SystemBackdropOption {
	public AppSystemBackdrop Backdrop {
		get;
		init;
	}

	public string DisplayName {
		get;
		init;
	} = string.Empty;

	public override string ToString() {
		return this.DisplayName;
	}
}

/// <summary>
/// アクセント色の選択肢
/// </summary>
public sealed class AccentColorOption {
	public AppAccentColor AccentColor {
		get;
		init;
	}

	public string DisplayName {
		get;
		init;
	} = string.Empty;

	public override string ToString() {
		return this.DisplayName;
	}
}