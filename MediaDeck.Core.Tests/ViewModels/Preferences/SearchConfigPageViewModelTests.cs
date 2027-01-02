using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Stores.Config.Model;
using MediaDeck.ViewModels.Preferences.Config;
using Shouldly;

namespace MediaDeck.Core.Tests.ViewModels.Preferences;

/// <summary>
/// <see cref="SearchConfigPageViewModel"/> のテストクラスです。
/// </summary>
public class SearchConfigPageViewModelTests {
	/// <summary>
	/// 設定を保存していないときの読み込み件数と日時検索粒度を検証します。
	/// </summary>
	[Fact]
	public void Defaults_AreShownAsIs() {
		var config = new SearchConfigModel();

		using var vm = new SearchConfigPageViewModel(config, new StubStringProvider());

		vm.InitialLoadCount.Value.ShouldBe(500);
		vm.IncrementalLoadCount.Value.ShouldBe(1000);
		vm.MaxLoadCount.Value.ShouldBe(3000);
		vm.DetailDateSearchPrecisionOptions.Select(x => x.Value).ShouldBe([
			DetailDateSearchPrecision.Year,
			DetailDateSearchPrecision.Month,
			DetailDateSearchPrecision.Day,
			DetailDateSearchPrecision.Hour,
			DetailDateSearchPrecision.Minute,
			DetailDateSearchPrecision.Second,
		]);
		vm.SelectedDetailDateSearchPrecision.Value?.Value.ShouldBe(DetailDateSearchPrecision.Day);
	}

	/// <summary>
	/// 設定画面を開いただけでは、保存済みの読み込み件数や未定義の日時検索粒度を書き換えないことを検証します。
	/// </summary>
	[Fact]
	public void OpeningPage_DoesNotChangeSavedValues() {
		var config = new SearchConfigModel();
		config.InitialLoadCount.Value = 200;
		config.IncrementalLoadCount.Value = 3000;
		config.MaxLoadCount.Value = 50000;
		config.DetailDateSearchPrecision.Value = (DetailDateSearchPrecision)999;

		using var vm = new SearchConfigPageViewModel(config, new StubStringProvider());

		(config.InitialLoadCount.Value, config.IncrementalLoadCount.Value, config.MaxLoadCount.Value).ShouldBe((200, 3000, 50000));
		(vm.InitialLoadCount.Value, vm.IncrementalLoadCount.Value, vm.MaxLoadCount.Value).ShouldBe((200, 3000, 50000));
		config.DetailDateSearchPrecision.Value.ShouldBe((DetailDateSearchPrecision)999);
		vm.SelectedDetailDateSearchPrecision.Value?.Value.ShouldBe(DetailDateSearchPrecision.Day);
	}

	/// <summary>
	/// 日時検索粒度の選択変更が設定モデルへ反映され、選択解除（<see langword="null"/>）では変わらないことを検証します。
	/// </summary>
	[Fact]
	public void ChangingDetailDateSearchPrecision_UpdatesConfigAndIgnoresNull() {
		var config = new SearchConfigModel();
		using var vm = new SearchConfigPageViewModel(config, new StubStringProvider());

		vm.SelectedDetailDateSearchPrecision.Value = vm.DetailDateSearchPrecisionOptions
			.Single(x => x.Value == DetailDateSearchPrecision.Minute);
		config.DetailDateSearchPrecision.Value.ShouldBe(DetailDateSearchPrecision.Minute);

		vm.SelectedDetailDateSearchPrecision.Value = null;
		config.DetailDateSearchPrecision.Value.ShouldBe(DetailDateSearchPrecision.Minute);
	}
}