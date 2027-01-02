using System.Text.Json;
using MediaDeck.Composition.Enum;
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
		var uiConfig = ReadUiConfig("""{ "ShowTabCloseButton": false, "ShowSortInToolbar": true, "ShowGroupInToolbar": true, "ShowFilterInToolbar": false }""");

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
	/// 「再生が終わったとき」が既定で「何もしない」で、設定ページで選んだ動きが反映され、選択が外れても変わらないことを検証します。
	/// </summary>
	[Fact]
	public void VideoEndAction_DefaultsToNoneAndFollowsConfigPage() {
		var uiConfig = new UiConfigModel();
		uiConfig.VideoEndAction.Value.ShouldBe(VideoEndAction.None);

		using var vm = CreateUiConfigPage(uiConfig);
		vm.VideoEndActionOptions.Select(x => x.Value).ShouldBe(Enum.GetValues<VideoEndAction>());
		vm.VideoEndActionOptions.Select(x => x.DisplayString).ShouldBe(vm.VideoEndActionOptions.Select(x => $"Config_Ui_VideoEndAction_{x.Value}"));
		vm.SelectedVideoEndAction.Value.ShouldBeSameAs(vm.VideoEndActionOptions[0]);

		vm.SelectedVideoEndAction.Value = vm.VideoEndActionOptions.Single(x => x.Value == VideoEndAction.LoopSearchResults);
		uiConfig.VideoEndAction.Value.ShouldBe(VideoEndAction.LoopSearchResults);
		vm.SelectedVideoEndAction.Value = null;
		uiConfig.VideoEndAction.Value.ShouldBe(VideoEndAction.LoopSearchResults);

		using var reopened = CreateUiConfigPage(uiConfig);
		reopened.SelectedVideoEndAction.Value!.Value.ShouldBe(VideoEndAction.LoopSearchResults);
	}

	/// <summary>
	/// 「再生が終わったとき」を、設定ファイルに決まった番号で保存して読み込めることを検証します。
	/// </summary>
	/// <param name="action">動き。</param>
	/// <param name="number">保存する番号。</param>
	[Theory]
	[InlineData(VideoEndAction.None, 0)]
	[InlineData(VideoEndAction.Close, 1)]
	[InlineData(VideoEndAction.LoopFile, 2)]
	[InlineData(VideoEndAction.LoopSearchResults, 3)]
	public void VideoEndAction_IsSavedAsNumberAndRestored(VideoEndAction action, int number) {
		var uiConfig = new UiConfigModel();
		uiConfig.VideoEndAction.Value = action;

		var json = JsonSerializer.Serialize(UiConfigModelForJson.CreateJson(uiConfig), ConfigJsonSerializerContext.Default.UiConfigModelForJson);

		JsonElement.Parse(json).GetProperty("VideoEndAction").GetInt32().ShouldBe(number);
		ReadUiConfig(json).VideoEndAction.Value.ShouldBe(action);
	}

	/// <summary>
	/// 「再生が終わったとき」がない前の版の設定ファイルと、定義にない番号の設定ファイルを読んでも、ほかの設定を保ち、設定ページには「何もしない」を表示することを検証します。
	/// </summary>
	/// <param name="json">設定ファイルの内容。</param>
	[Theory]
	[InlineData("""{ "ShowTabCloseButton": false }""")]
	[InlineData("""{ "ShowTabCloseButton": false, "VideoEndAction": 99 }""")]
	public void VideoEndAction_MissingOrUnknownNumber_ShowsNone(string json) {
		var uiConfig = ReadUiConfig(json);

		uiConfig.ShowTabCloseButton.Value.ShouldBeFalse();
		using var vm = CreateUiConfigPage(uiConfig);
		vm.SelectedVideoEndAction.Value!.Value.ShouldBe(VideoEndAction.None);
	}

	/// <summary>
	/// 「地図の種類」が既定で「OpenStreetMap（標準）」で、全 8 種類の選択肢が設定ページに並び、選択変更が反映され、選択が外れても変わらないことを検証します。
	/// </summary>
	[Fact]
	public void MapStyle_DefaultsToStandardAndFollowsConfigPage() {
		var uiConfig = new UiConfigModel();
		uiConfig.MapStyle.Value.ShouldBe(MapStyle.OsmStandard);

		using var vm = CreateUiConfigPage(uiConfig);
		vm.MapStyleOptions.Count.ShouldBe(8);
		vm.MapStyleOptions.Select(x => x.Value).ShouldBe(Enum.GetValues<MapStyle>());
		vm.MapStyleOptions.Select(x => x.DisplayString).ShouldBe(vm.MapStyleOptions.Select(x => $"Config_Ui_MapStyle_{x.Value}"));
		vm.SelectedMapStyle.Value.ShouldBeSameAs(vm.MapStyleOptions[0]);
		vm.MapStyleOptions[0].Value.ShouldBe(MapStyle.OsmStandard);

		vm.SelectedMapStyle.Value = vm.MapStyleOptions.Single(x => x.Value == MapStyle.GsiPhoto);
		uiConfig.MapStyle.Value.ShouldBe(MapStyle.GsiPhoto);
		vm.SelectedMapStyle.Value = null;
		uiConfig.MapStyle.Value.ShouldBe(MapStyle.GsiPhoto);

		using var reopened = CreateUiConfigPage(uiConfig);
		reopened.SelectedMapStyle.Value!.Value.ShouldBe(MapStyle.GsiPhoto);
	}

	/// <summary>
	/// 「地図の種類」を、設定ファイルに決まった番号で保存して読み込めることを検証します。
	/// </summary>
	/// <param name="style">地図の種類。</param>
	/// <param name="number">保存する番号。</param>
	[Theory]
	[InlineData(MapStyle.OsmStandard, 0)]
	[InlineData(MapStyle.OsmDark, 1)]
	[InlineData(MapStyle.OsmMuted, 2)]
	[InlineData(MapStyle.Auto, 3)]
	[InlineData(MapStyle.OpenTopoMap, 4)]
	[InlineData(MapStyle.GsiStandard, 5)]
	[InlineData(MapStyle.GsiPale, 6)]
	[InlineData(MapStyle.GsiPhoto, 7)]
	public void MapStyle_IsSavedAsNumberAndRestored(MapStyle style, int number) {
		var uiConfig = new UiConfigModel();
		uiConfig.MapStyle.Value = style;

		var json = JsonSerializer.Serialize(UiConfigModelForJson.CreateJson(uiConfig), ConfigJsonSerializerContext.Default.UiConfigModelForJson);

		JsonElement.Parse(json).GetProperty("MapStyle").GetInt32().ShouldBe(number);
		ReadUiConfig(json).MapStyle.Value.ShouldBe(style);
	}

	/// <summary>
	/// 「地図の種類」がない前の版の設定ファイルと、定義にない番号の設定ファイルを読んでも、ほかの設定を保ち、設定ページには「OpenStreetMap（標準）」を表示することを検証します。
	/// </summary>
	/// <param name="json">設定ファイルの内容。</param>
	[Theory]
	[InlineData("""{ "ShowTabCloseButton": false }""")]
	[InlineData("""{ "ShowTabCloseButton": false, "MapStyle": 99 }""")]
	public void MapStyle_MissingOrUnknownNumber_ShowsStandard(string json) {
		var uiConfig = ReadUiConfig(json);

		uiConfig.ShowTabCloseButton.Value.ShouldBeFalse();
		using var vm = CreateUiConfigPage(uiConfig);
		vm.SelectedMapStyle.Value!.Value.ShouldBe(MapStyle.OsmStandard);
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
	/// 設定ファイルの内容から UI 設定を読み込みます。
	/// </summary>
	/// <param name="json">UI 設定の JSON</param>
	/// <returns>UI 設定</returns>
	private static UiConfigModel ReadUiConfig(string json) {
		using var provider = new ServiceCollection().AddTransient<UiConfigModel>().BuildServiceProvider();
		var dto = JsonSerializer.Deserialize(json, ConfigJsonSerializerContext.Default.UiConfigModelForJson).ShouldNotBeNull();
		return UiConfigModelForJson.CreateModel(dto, provider);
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