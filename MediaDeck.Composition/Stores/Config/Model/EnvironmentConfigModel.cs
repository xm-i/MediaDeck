using GenJsonConfig.Attributes;
using MediaDeck.Composition.Enum;

namespace MediaDeck.Composition.Stores.Config.Model;

[Inject(InjectServiceLifetime.Singleton)]
[GenerateJsonConfigDto]
public class EnvironmentConfigModel {
	/// <summary>
	/// アプリケーションのテーマ設定
	/// </summary>
	public ReactiveProperty<AppTheme> Theme {
		get;
	} = new(AppTheme.Default);

	/// <summary>
	/// アプリケーションのシステムバックドロップ設定
	/// </summary>
	public ReactiveProperty<AppSystemBackdrop> SystemBackdrop {
		get;
	} = new(AppSystemBackdrop.Mica);

	/// <summary>
	/// アプリケーションのアクセント色設定
	/// </summary>
	public ReactiveProperty<AppAccentColor> AccentColor {
		get;
	} = new(AppAccentColor.System);

	/// <summary>
	/// 新しいバージョンを自動確認するかどうか（起動時と起動中の一定間隔。Unpackaged 版・Store 版とも有効。設定名は互換性のため据え置き）
	/// </summary>
	public ReactiveProperty<bool> CheckForUpdatesOnStartup {
		get;
	} = new(true);

	/// <summary>
	/// 利用者が「このバージョンをスキップ」したバージョン（例: 1.2.0）。自動の通知とタイトルバーのボタンを出さない。未設定は空文字
	/// </summary>
	public ReactiveProperty<string> SkippedUpdateVersion {
		get;
	} = new(string.Empty);
}