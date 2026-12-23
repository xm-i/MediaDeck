using MediaDeck.Composition.Interfaces;
using MediaDeck.Composition.Stores.Config.Model;
using MediaDeck.Composition.Stores.State.Model;
using MediaDeck.Core.Stores.State;
using MediaDeck.ViewModels;
using MediaDeck.ViewModels.Preferences.Config;
using Moq;
using Shouldly;

namespace MediaDeck.Core.Tests.ViewModels;

/// <summary>
/// <see cref="UiConfigModel"/>、<see cref="UiConfigPageViewModel"/>、および <see cref="TabViewModel.ShowTabCloseButton"/> の単体テスト。
/// </summary>
public sealed class UiConfigTests {
	/// <summary>
	/// <see cref="UiConfigModel"/> の既定値でタブの閉じるボタン表示が有効（true）であることを検証します。
	/// </summary>
	[Fact]
	public void UiConfigModel_DefaultValues_ShowTabCloseButtonIsTrue() {
		var model = new UiConfigModel();
		model.ShowTabCloseButton.Value.ShouldBeTrue();
	}

	/// <summary>
	/// <see cref="UiConfigPageViewModel"/> が <see cref="UiConfigModel"/> の初期値を読み込み、変更を反映することを検証します。
	/// </summary>
	[Fact]
	public void UiConfigPageViewModel_ReflectsAndUpdatesUiConfigModel() {
		var uiConfig = new UiConfigModel();
		uiConfig.ShowTabCloseButton.Value = false;

		var stringProvider = new Mock<IStringProvider>();
		stringProvider.Setup(x => x.GetString(It.IsAny<string>())).Returns<string>(k => k);

		using var vm = new UiConfigPageViewModel(uiConfig, stringProvider.Object);
		vm.ShowTabCloseButton.Value.ShouldBeFalse();

		vm.ShowTabCloseButton.Value = true;
		uiConfig.ShowTabCloseButton.Value.ShouldBeTrue();

		vm.ShowTabCloseButton.Value = false;
		uiConfig.ShowTabCloseButton.Value.ShouldBeFalse();
	}

	/// <summary>
	/// 動画の続きから再生する設定が既定で有効（true）で、設定ページから切り替えられることを検証します。
	/// </summary>
	[Fact]
	public void ResumeVideoPlayback_DefaultsToTrueAndFollowsConfigPage() {
		var uiConfig = new UiConfigModel();
		uiConfig.ResumeVideoPlayback.Value.ShouldBeTrue();

		using var vm = new UiConfigPageViewModel(uiConfig, new StubStringProvider());
		vm.ResumeVideoPlayback.Value.ShouldBeTrue();

		vm.ResumeVideoPlayback.Value = false;
		uiConfig.ResumeVideoPlayback.Value.ShouldBeFalse();
	}

	/// <summary>
	/// 動画のホバープレビューが既定でオフで、設定ページの変更が <see cref="UiConfigModel"/> に反映されることを検証します。
	/// </summary>
	[Fact]
	public void VideoHoverPreview_IsOffByDefaultAndFollowsConfigPage() {
		var uiConfig = new UiConfigModel();
		uiConfig.VideoHoverPreview.Value.ShouldBeFalse();

		using var vm = new UiConfigPageViewModel(uiConfig, new StubStringProvider());
		vm.VideoHoverPreview.Value.ShouldBeFalse();

		vm.VideoHoverPreview.Value = true;
		uiConfig.VideoHoverPreview.Value.ShouldBeTrue();
	}

	/// <summary>
	/// 「評価を付けたら次のファイルへ進む」設定が既定でオフで、設定ページの変更が <see cref="UiConfigModel"/> に反映されることを検証します。
	/// </summary>
	[Fact]
	public void UiConfigPageViewModel_AdvanceAfterRating_IsOffByDefaultAndUpdatesModel() {
		var uiConfig = new UiConfigModel();
		uiConfig.AdvanceAfterRating.Value.ShouldBeFalse();

		using var vm = new UiConfigPageViewModel(uiConfig, new StubStringProvider());
		vm.AdvanceAfterRating.Value.ShouldBeFalse();

		vm.AdvanceAfterRating.Value = true;
		uiConfig.AdvanceAfterRating.Value.ShouldBeTrue();

		using var reopened = new UiConfigPageViewModel(uiConfig, new StubStringProvider());
		reopened.AdvanceAfterRating.Value.ShouldBeTrue();
	}

	/// <summary>
	/// <see cref="TabViewModel.ShowTabCloseButton"/> が <see cref="UiConfigModel.ShowTabCloseButton"/> の変更に追従することを検証します。
	/// </summary>
	[Fact]
	public void TabViewModel_ShowTabCloseButton_FollowsUiConfigChanges() {
		var uiConfig = new UiConfigModel();
		var stateStore = new Mock<IStateStore>();
		var tabState = new TabStateModel(new Mock<IServiceProvider>().Object, new SearchStateModel(), new ViewerStateModel());

		using var tabVm = new TabViewModel(
			tabState,
			stateStore.Object,
			() => throw new NotSupportedException(),
			uiConfig);

		tabVm.ShowTabCloseButton.Value.ShouldBeTrue();

		uiConfig.ShowTabCloseButton.Value = false;
		tabVm.ShowTabCloseButton.Value.ShouldBeFalse();

		uiConfig.ShowTabCloseButton.Value = true;
		tabVm.ShowTabCloseButton.Value.ShouldBeTrue();
	}
}