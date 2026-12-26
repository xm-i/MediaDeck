using MediaDeck.Composition.Interfaces;
using MediaDeck.Composition.Interfaces.Services;
using MediaDeck.Composition.Stores.Config.Model;
using MediaDeck.Composition.Stores.State.Model;
using MediaDeck.Core.Stores.State;
using MediaDeck.ViewModels;
using MediaDeck.ViewModels.Preferences.Config;
using Microsoft.Extensions.Logging.Abstractions;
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

		using var vm = CreateUiConfigPage(uiConfig, stringProvider.Object);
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

		using var vm = CreateUiConfigPage(uiConfig);
		vm.ResumeVideoPlayback.Value.ShouldBeTrue();

		vm.ResumeVideoPlayback.Value = false;
		uiConfig.ResumeVideoPlayback.Value.ShouldBeFalse();
	}

	/// <summary>
	/// 動画のホバープレビューが既定でオンで、設定ページの変更が <see cref="UiConfigModel"/> に反映されることを検証します。
	/// </summary>
	[Fact]
	public void VideoHoverPreview_IsOnByDefaultAndFollowsConfigPage() {
		var uiConfig = new UiConfigModel();
		uiConfig.VideoHoverPreview.Value.ShouldBeTrue();

		using var vm = CreateUiConfigPage(uiConfig);
		vm.VideoHoverPreview.Value.ShouldBeTrue();

		vm.VideoHoverPreview.Value = false;
		uiConfig.VideoHoverPreview.Value.ShouldBeFalse();
	}

	/// <summary>
	/// 「評価を付けたら次のファイルへ進む」設定が既定でオフで、設定ページの変更が <see cref="UiConfigModel"/> に反映されることを検証します。
	/// </summary>
	[Fact]
	public void UiConfigPageViewModel_AdvanceAfterRating_IsOffByDefaultAndUpdatesModel() {
		var uiConfig = new UiConfigModel();
		uiConfig.AdvanceAfterRating.Value.ShouldBeFalse();

		using var vm = CreateUiConfigPage(uiConfig);
		vm.AdvanceAfterRating.Value.ShouldBeFalse();

		vm.AdvanceAfterRating.Value = true;
		uiConfig.AdvanceAfterRating.Value.ShouldBeTrue();

		using var reopened = CreateUiConfigPage(uiConfig);
		reopened.AdvanceAfterRating.Value.ShouldBeTrue();
	}

	/// <summary>
	/// 「閲覧履歴を記録する」設定が既定でオンで、設定ページの変更が <see cref="UiConfigModel"/> に反映されることを検証します。
	/// </summary>
	[Fact]
	public void UiConfigPageViewModel_RecordViewHistory_IsOnByDefaultAndUpdatesModel() {
		var uiConfig = new UiConfigModel();
		using var vm = CreateUiConfigPage(uiConfig);
		vm.RecordViewHistory.Value.ShouldBeTrue();

		vm.RecordViewHistory.Value = false;
		uiConfig.RecordViewHistory.Value.ShouldBeFalse();
	}

	/// <summary>
	/// 閲覧履歴の消去が終わるまで次の消去を受け付けず、成功と失敗をそれぞれのメッセージで伝えることを検証します。
	/// </summary>
	[Fact]
	public async Task UiConfigPageViewModel_ClearViewHistory_ReportsResult() {
		var clearing = new TaskCompletionSource();
		var service = new Mock<IMediaViewHistoryService>();
		service.Setup(x => x.ClearAsync()).Returns(clearing.Task);
		using var vm = CreateUiConfigPage(new UiConfigModel(), viewHistoryService: service.Object);

		var first = vm.ClearViewHistoryAsync();
		vm.IsClearingViewHistory.Value.ShouldBeTrue();
		await vm.ClearViewHistoryAsync();
		service.Verify(x => x.ClearAsync(), Times.Once);
		clearing.SetResult();
		await first;
		vm.IsClearingViewHistory.Value.ShouldBeFalse();
		vm.ViewHistorySuccessMessage.Value.ShouldBe("UiConfigPage_ViewHistoryCleared");
		vm.ViewHistoryErrorMessage.Value.ShouldBeEmpty();

		service.Setup(x => x.ClearAsync()).ThrowsAsync(new InvalidOperationException("write failed"));
		await vm.ClearViewHistoryAsync();
		vm.IsClearingViewHistory.Value.ShouldBeFalse();
		vm.ViewHistorySuccessMessage.Value.ShouldBeEmpty();
		vm.ViewHistoryErrorMessage.Value.ShouldBe("UiConfigPage_ViewHistoryClearError");
	}

	/// <summary>
	/// UI 設定ページの ViewModel を作ります。
	/// </summary>
	/// <param name="uiConfig">UI 設定</param>
	/// <param name="stringProvider">文字列プロバイダー。省略した場合はキーをそのまま返すもの</param>
	/// <param name="viewHistoryService">閲覧履歴のサービス。省略した場合は何もしないもの</param>
	/// <returns>ViewModel</returns>
	private static UiConfigPageViewModel CreateUiConfigPage(UiConfigModel uiConfig, IStringProvider? stringProvider = null, IMediaViewHistoryService? viewHistoryService = null) {
		return new UiConfigPageViewModel(
			uiConfig,
			viewHistoryService ?? Mock.Of<IMediaViewHistoryService>(),
			stringProvider ?? new StubStringProvider(),
			NullLogger<UiConfigPageViewModel>.Instance);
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