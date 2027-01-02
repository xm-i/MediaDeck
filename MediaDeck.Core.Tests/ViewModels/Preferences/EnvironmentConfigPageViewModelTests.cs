using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces.Services;
using MediaDeck.Composition.Stores.Config.Model;
using MediaDeck.ViewModels.Preferences.Config;
using Moq;
using Shouldly;

namespace MediaDeck.Core.Tests.ViewModels.Preferences;

/// <summary>
/// <see cref="EnvironmentConfigPageViewModel"/> の、テーマ・背景・アクセント色の設定の単体テスト。
/// </summary>
public sealed class EnvironmentConfigPageViewModelTests {
	/// <summary>
	/// 選択を変えると設定に反映され、画面側の選択が外れて値なしが届いても設定が変わらないことを検証します。
	/// </summary>
	[Fact]
	public void SelectedOptions_UpdateModelAndIgnoreNull() {
		var config = new EnvironmentConfigModel();
		using var vm = new EnvironmentConfigPageViewModel(config, new StubStringProvider(), Mock.Of<IAppPathProvider>());

		config.Theme.Value.ShouldBe(AppTheme.Dark);
		vm.SelectedTheme.Value.Theme.ShouldBe(AppTheme.Dark);

		vm.SelectedTheme.Value = vm.ThemeOptions.Single(x => x.Theme == AppTheme.Light);
		vm.SelectedSystemBackdrop.Value = vm.SystemBackdropOptions.Single(x => x.Backdrop == AppSystemBackdrop.Acrylic);
		vm.SelectedAccentColor.Value = vm.AccentColorOptions.Single(x => x.AccentColor == AppAccentColor.Slate);

		config.Theme.Value.ShouldBe(AppTheme.Light);
		config.SystemBackdrop.Value.ShouldBe(AppSystemBackdrop.Acrylic);
		config.AccentColor.Value.ShouldBe(AppAccentColor.Slate);

		vm.SelectedTheme.Value = null!;
		vm.SelectedSystemBackdrop.Value = null!;
		vm.SelectedAccentColor.Value = null!;

		config.Theme.Value.ShouldBe(AppTheme.Light);
		config.SystemBackdrop.Value.ShouldBe(AppSystemBackdrop.Acrylic);
		config.AccentColor.Value.ShouldBe(AppAccentColor.Slate);
	}
}