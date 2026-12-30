using System.Text.Json;
using MediaDeck.Composition.Interfaces;
using MediaDeck.Composition.Stores.Config.Model;
using MediaDeck.Composition.Stores.State.Model;
using MediaDeck.Core.Stores.State;
using MediaDeck.Store.SerializerContext;
using MediaDeck.ViewModels;
using MediaDeck.ViewModels.Preferences.Config;
using Microsoft.Extensions.DependencyInjection;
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
	/// 並べ替え・グループ・フィルターを検索バーに表示する設定が、どれも既定で無効（false）で、設定ページから 1 つずつ切り替えられることを検証します。
	/// </summary>
	[Fact]
	public void ShowInSearchBar_DefaultsToFalseAndFollowsConfigPageOneByOne() {
		var uiConfig = new UiConfigModel();
		GetValues().ShouldBe([false, false, false]);

		using var vm = CreateUiConfigPage(uiConfig);
		new[] { vm.ShowSortInSearchBar.Value, vm.ShowGroupInSearchBar.Value, vm.ShowFilterInSearchBar.Value }.ShouldBe([false, false, false]);

		vm.ShowSortInSearchBar.Value = true;
		GetValues().ShouldBe([true, false, false]);

		vm.ShowGroupInSearchBar.Value = true;
		GetValues().ShouldBe([true, true, false]);

		vm.ShowFilterInSearchBar.Value = true;
		GetValues().ShouldBe([true, true, true]);

		bool[] GetValues() {
			return [uiConfig.ShowSortInSearchBar.Value, uiConfig.ShowGroupInSearchBar.Value, uiConfig.ShowFilterInSearchBar.Value];
		}
	}

	/// <summary>
	/// 前の版の設定ファイルに残っている、なくなった項目（ツールバーに表示する項目）を、エラーにせず読み飛ばすことを検証します。
	/// </summary>
	[Fact]
	public void UiConfigModel_FileWithRemovedToolbarItems_IgnoresThem() {
		using var provider = new ServiceCollection().AddTransient<UiConfigModel>().BuildServiceProvider();
		var json = """{ "ShowTabCloseButton": false, "ShowSortInToolbar": true, "ShowGroupInToolbar": true, "ShowFilterInToolbar": false }""";

		var dto = JsonSerializer.Deserialize(json, ConfigJsonSerializerContext.Default.UiConfigModelForJson).ShouldNotBeNull();
		var uiConfig = UiConfigModelForJson.CreateModel(dto, provider);

		uiConfig.ShowTabCloseButton.Value.ShouldBeFalse();
		uiConfig.ShowSortInSearchBar.Value.ShouldBeFalse();
		uiConfig.ShowGroupInSearchBar.Value.ShouldBeFalse();
		uiConfig.ShowFilterInSearchBar.Value.ShouldBeFalse();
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
	/// ビューの表示の設定が既定ですべてオンで、設定ページの変更が、対応するビューの設定だけに反映されることを検証します。
	/// </summary>
	[Fact]
	public void UiConfigPageViewModel_ViewerVisibilities_AreOnByDefaultAndUpdateOwnSetting() {
		var viewerTypes = Enum.GetValues<ViewerType>();
		for (var i = 0; i < viewerTypes.Length; i++) {
			var uiConfig = new UiConfigModel();
			viewerTypes.ShouldAllBe(x => uiConfig.IsViewerVisible(x));
			using var vm = CreateUiConfigPage(uiConfig);
			vm.ViewerVisibilities.Select(x => x.Name).ShouldBe(viewerTypes.Select(x => $"ViewerType_{x}"));
			vm.ViewerVisibilities.ShouldAllBe(x => x.IsVisible.Value && x.CanChange.Value && x.IconGlyph.Length == 1);

			vm.ViewerVisibilities[i].IsVisible.Value = false;

			viewerTypes.Where(x => !uiConfig.IsViewerVisible(x)).ShouldBe([viewerTypes[i]]);
			using var reopened = CreateUiConfigPage(uiConfig);
			reopened.ViewerVisibilities[i].IsVisible.Value.ShouldBeFalse();
		}
	}

	/// <summary>
	/// グリッドとリストは、一方を隠すともう一方を隠せなくなり、表示に戻すと両方を変えられることを検証します。
	/// </summary>
	/// <param name="hidden">隠すビュー。</param>
	/// <param name="remaining">残るビュー。</param>
	[Theory]
	[InlineData(ViewerType.Wrap, ViewerType.List)]
	[InlineData(ViewerType.List, ViewerType.Wrap)]
	public void ViewerVisibilities_GridAndList_CannotHideBoth(ViewerType hidden, ViewerType remaining) {
		var uiConfig = new UiConfigModel();
		using var vm = CreateUiConfigPage(uiConfig);

		vm.ViewerVisibilities[(int)hidden].IsVisible.Value = false;

		vm.ViewerVisibilities.Where(x => !x.CanChange.Value).ShouldHaveSingleItem().ShouldBeSameAs(vm.ViewerVisibilities[(int)remaining]);
		uiConfig.GetFileListViewer().ShouldBe(remaining);

		vm.ViewerVisibilities[(int)hidden].IsVisible.Value = true;
		vm.ViewerVisibilities.ShouldAllBe(x => x.CanChange.Value);
	}

	/// <summary>
	/// 設定ファイルでグリッドとリストの両方が隠されていても、グリッドを使え、設定ページではどちらも表示に戻せることを検証します。
	/// </summary>
	[Fact]
	public void ViewerVisibilities_BothGridAndListAreHidden_KeepsGridAndCanRestore() {
		var uiConfig = new UiConfigModel();
		uiConfig.ShowWrapViewer.Value = false;
		uiConfig.ShowListViewer.Value = false;
		using var vm = CreateUiConfigPage(uiConfig);

		uiConfig.IsViewerVisible(ViewerType.Wrap).ShouldBeTrue();
		uiConfig.IsViewerVisible(ViewerType.List).ShouldBeFalse();
		uiConfig.GetFileListViewer().ShouldBe(ViewerType.Wrap);
		vm.ViewerVisibilities.ShouldAllBe(x => x.CanChange.Value);
	}

	/// <summary>
	/// UI 設定ページの ViewModel を作ります。
	/// </summary>
	/// <param name="uiConfig">UI 設定</param>
	/// <param name="stringProvider">文字列プロバイダー。省略した場合はキーをそのまま返すもの</param>
	/// <returns>ViewModel</returns>
	private static UiConfigPageViewModel CreateUiConfigPage(UiConfigModel uiConfig, IStringProvider? stringProvider = null) {
		return new UiConfigPageViewModel(uiConfig, stringProvider ?? new StubStringProvider());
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