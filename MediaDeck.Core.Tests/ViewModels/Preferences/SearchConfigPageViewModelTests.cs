using MediaDeck.Composition.Stores.Config.Model;
using MediaDeck.ViewModels.Preferences.Config;
using Shouldly;

namespace MediaDeck.Core.Tests.ViewModels.Preferences;

/// <summary>
/// <see cref="SearchConfigPageViewModel"/> のテストクラスです。
/// </summary>
public class SearchConfigPageViewModelTests {
	/// <summary>
	/// 設定を保存していないときの読み込み件数を検証します。
	/// </summary>
	[Fact]
	public void Defaults_AreShownAsIs() {
		var config = new SearchConfigModel();

		using var vm = new SearchConfigPageViewModel(config, new StubStringProvider());

		vm.InitialLoadCount.Value.ShouldBe(500);
		vm.IncrementalLoadCount.Value.ShouldBe(1000);
		vm.MaxLoadCount.Value.ShouldBe(3000);
	}

	/// <summary>
	/// 設定画面を開いただけでは、保存済みの読み込み件数を既定値などに書き換えないことを検証します。
	/// </summary>
	[Fact]
	public void OpeningPage_DoesNotChangeSavedValues() {
		var config = new SearchConfigModel();
		config.InitialLoadCount.Value = 200;
		config.IncrementalLoadCount.Value = 3000;
		config.MaxLoadCount.Value = 50000;

		using var vm = new SearchConfigPageViewModel(config, new StubStringProvider());

		(config.InitialLoadCount.Value, config.IncrementalLoadCount.Value, config.MaxLoadCount.Value).ShouldBe((200, 3000, 50000));
		(vm.InitialLoadCount.Value, vm.IncrementalLoadCount.Value, vm.MaxLoadCount.Value).ShouldBe((200, 3000, 50000));
	}
}