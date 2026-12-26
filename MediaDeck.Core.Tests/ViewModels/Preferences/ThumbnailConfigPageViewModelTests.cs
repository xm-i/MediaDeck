using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Stores.Config.Model;
using MediaDeck.ViewModels.Preferences.Config;
using Shouldly;

namespace MediaDeck.Core.Tests.ViewModels.Preferences;

/// <summary>
/// <see cref="ThumbnailConfigPageViewModel"/> の、サムネイルの枠への合わせ方の設定の単体テスト。
/// </summary>
public sealed class ThumbnailConfigPageViewModelTests {
	/// <summary>
	/// 既定では枠いっぱいに表示する設定で、選択を変えると設定モデルに反映されることを検証します。
	/// </summary>
	[Fact]
	public void SelectedFitMode_DefaultsToCoverAndUpdatesModel() {
		var config = new ThumbnailConfigModel();
		using var vm = new ThumbnailConfigPageViewModel(config, new StubStringProvider());

		vm.SelectedFitMode.Value.FitMode.ShouldBe(ThumbnailFitMode.Cover);

		vm.SelectedFitMode.Value = vm.FitModeOptions.Single(x => x.FitMode == ThumbnailFitMode.Contain);
		config.FitMode.Value.ShouldBe(ThumbnailFitMode.Contain);
	}

	/// <summary>
	/// 保存されている設定が選択済みの状態で開き、選択が外れても設定が変わらないことを検証します。
	/// </summary>
	[Fact]
	public void SelectedFitMode_ReflectsModelAndIgnoresNull() {
		var config = new ThumbnailConfigModel();
		config.FitMode.Value = ThumbnailFitMode.Fill;
		using var vm = new ThumbnailConfigPageViewModel(config, new StubStringProvider());

		vm.SelectedFitMode.Value.FitMode.ShouldBe(ThumbnailFitMode.Fill);

		vm.SelectedFitMode.Value = null!;
		config.FitMode.Value.ShouldBe(ThumbnailFitMode.Fill);
	}

	/// <summary>
	/// 選択肢が、すべての合わせ方を 1 つずつ、名前と説明付きで含むことを検証します。
	/// </summary>
	[Fact]
	public void FitModeOptions_ContainAllModes() {
		using var vm = new ThumbnailConfigPageViewModel(new ThumbnailConfigModel(), new StubStringProvider());

		vm.FitModeOptions.Select(x => x.FitMode).ShouldBe(Enum.GetValues<ThumbnailFitMode>());
		vm.FitModeOptions.Select(x => x.DisplayName).ShouldBe(vm.FitModeOptions.Select(x => $"Config_Thumbnail_FitMode_{x.FitMode}"));
		vm.FitModeOptions.Select(x => x.Description).ShouldBe(vm.FitModeOptions.Select(x => $"Config_Thumbnail_FitMode_{x.FitMode}Description"));
	}

	/// <summary>
	/// 既定では拡大しない設定で、切り替えると設定モデルに反映されることを検証します。
	/// </summary>
	[Fact]
	public void DisableEnlargement_DefaultsToTrueAndUpdatesModel() {
		var config = new ThumbnailConfigModel();
		using var vm = new ThumbnailConfigPageViewModel(config, new StubStringProvider());

		vm.DisableEnlargement.Value.ShouldBeTrue();

		vm.DisableEnlargement.Value = false;
		config.DisableEnlargement.Value.ShouldBeFalse();
	}
}