using System.Globalization;
using MediaDeck.Common.Utilities;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Stores.Config.Model;
using MediaDeck.ViewModels.Preferences.Config;
using Shouldly;

namespace MediaDeck.Core.Tests.ViewModels.Preferences;

/// <summary>
/// <see cref="LanguageConfigPageViewModel"/> の単体テスト。
/// </summary>
public sealed class LanguageConfigPageViewModelTests {
	/// <summary>
	/// OS の表示言語から、対応言語のうち最も近いタグが選ばれることを検証します。
	/// </summary>
	/// <param name="cultureName">OS の表示言語</param>
	/// <param name="expected">選ばれるべき言語タグ</param>
	[Theory]
	[InlineData("ja-JP", "ja-JP")]
	[InlineData("en-US", "en-US")]
	[InlineData("en-GB", "en-US")]
	[InlineData("de-AT", "de-DE")]
	[InlineData("fr-CA", "fr-FR")]
	[InlineData("es-MX", "es-ES")]
	[InlineData("pt-PT", "pt-BR")]
	[InlineData("zh-CN", "zh-CN")]
	[InlineData("zh-SG", "zh-CN")]
	[InlineData("zh-Hans", "zh-CN")]
	[InlineData("zh-TW", "zh-TW")]
	[InlineData("zh-HK", "zh-TW")]
	[InlineData("zh-Hant", "zh-TW")]
	[InlineData("ko-KR", "ko-KR")]
	[InlineData("nl-NL", "en-US")]
	[InlineData("th-TH", "en-US")]
	public void ResolveSystemDefaultLanguage_ReturnsClosestSupportedLanguage(string cultureName, string expected) {
		LanguageConfigPageViewModel.ResolveSystemDefaultLanguage(new CultureInfo(cultureName)).ShouldBe(expected);
	}

	/// <summary>
	/// インバリアントカルチャなど言語が特定できない場合は英語になることを検証します。
	/// </summary>
	[Fact]
	public void ResolveSystemDefaultLanguage_InvariantCulture_ReturnsEnglish() {
		LanguageConfigPageViewModel.ResolveSystemDefaultLanguage(CultureInfo.InvariantCulture).ShouldBe("en-US");
	}

	/// <summary>
	/// 初期設定から別の言語へ変更したときだけ再起動案内フラグが true になり、元に戻すと false に戻ることを検証します。
	/// </summary>
	[Fact]
	public void IsRestartRequired_TrueOnlyWhenChangedFromInitialLanguage() {
		var model = new LanguageConfigModel();
		model.Language.Value = "ja-JP";
		using var vm = new LanguageConfigPageViewModel(model, new StubStringProvider());

		vm.IsRestartRequired.Value.ShouldBeFalse();

		var englishOption = vm.LanguageOptions.Single(x => x.Tag == "en-US");
		vm.SelectedLanguage.Value = englishOption;
		vm.IsRestartRequired.Value.ShouldBeTrue();
		model.Language.Value.ShouldBe("en-US");

		var japaneseOption = vm.LanguageOptions.Single(x => x.Tag == "ja-JP");
		vm.SelectedLanguage.Value = japaneseOption;
		vm.IsRestartRequired.Value.ShouldBeFalse();
		model.Language.Value.ShouldBe("ja-JP");
	}

	/// <summary>
	/// 日付の形式と週の始まりの変更が設定に反映され、どちらか一方でも初期値と違う間は再起動案内が出ることを検証します。
	/// </summary>
	[Fact]
	public void DateSettings_UpdateModelAndRequireRestartWhileChanged() {
		var model = new LanguageConfigModel();
		using var vm = new LanguageConfigPageViewModel(model, new StubStringProvider());
		vm.SelectedDateFormat.Value.DateFormat.ShouldBe(AppDateFormat.Default);
		vm.SelectedFirstDayOfWeek.Value.DayOfWeek.ShouldBeNull();
		vm.IsRestartRequired.Value.ShouldBeFalse();

		vm.SelectedDateFormat.Value = vm.DateFormatOptions.Single(x => x.DateFormat == AppDateFormat.YearMonthDayHyphen);
		vm.SelectedFirstDayOfWeek.Value = vm.FirstDayOfWeekOptions.Single(x => x.DayOfWeek == DayOfWeek.Monday);
		model.DateFormat.Value.ShouldBe(AppDateFormat.YearMonthDayHyphen);
		model.FirstDayOfWeek.Value.ShouldBe(DayOfWeek.Monday);
		vm.IsRestartRequired.Value.ShouldBeTrue();

		vm.SelectedDateFormat.Value = vm.DateFormatOptions[0];
		vm.IsRestartRequired.Value.ShouldBeTrue();

		vm.SelectedFirstDayOfWeek.Value = vm.FirstDayOfWeekOptions[0];
		model.FirstDayOfWeek.Value.ShouldBeNull();
		vm.IsRestartRequired.Value.ShouldBeFalse();
	}

	/// <summary>
	/// 保存済みの設定が選択された状態で開くことを検証します。設定ファイルに未知の値がある場合は「自動」にします。
	/// </summary>
	[Fact]
	public void DateSettings_SelectSavedValuesAndFallBackToAutomatic() {
		var model = new LanguageConfigModel();
		model.DateFormat.Value = AppDateFormat.DayMonthYearDot;
		model.FirstDayOfWeek.Value = DayOfWeek.Saturday;
		using (var vm = new LanguageConfigPageViewModel(model, new StubStringProvider())) {
			vm.SelectedDateFormat.Value.DateFormat.ShouldBe(AppDateFormat.DayMonthYearDot);
			vm.SelectedFirstDayOfWeek.Value.DayOfWeek.ShouldBe(DayOfWeek.Saturday);
			vm.IsRestartRequired.Value.ShouldBeFalse();
		}

		model.DateFormat.Value = (AppDateFormat)999;
		model.FirstDayOfWeek.Value = (DayOfWeek)9;
		using (var vm = new LanguageConfigPageViewModel(model, new StubStringProvider())) {
			vm.SelectedDateFormat.Value.ShouldBeSameAs(vm.DateFormatOptions[0]);
			vm.SelectedFirstDayOfWeek.Value.ShouldBeSameAs(vm.FirstDayOfWeekOptions[0]);
			vm.IsRestartRequired.Value.ShouldBeFalse();
		}
	}

	/// <summary>
	/// 画面側の選択が外れて値なしが届いても、設定が変わらないことを検証します。
	/// </summary>
	[Fact]
	public void SelectedOptions_IgnoreNull() {
		var model = new LanguageConfigModel();
		model.Language.Value = "de-DE";
		model.DateFormat.Value = AppDateFormat.DayMonthYearDot;
		model.FirstDayOfWeek.Value = DayOfWeek.Saturday;
		using var vm = new LanguageConfigPageViewModel(model, new StubStringProvider());

		vm.SelectedLanguage.Value = null!;
		vm.SelectedDateFormat.Value = null!;
		vm.SelectedFirstDayOfWeek.Value = null!;

		model.Language.Value.ShouldBe("de-DE");
		model.DateFormat.Value.ShouldBe(AppDateFormat.DayMonthYearDot);
		model.FirstDayOfWeek.Value.ShouldBe(DayOfWeek.Saturday);
		vm.IsRestartRequired.Value.ShouldBeFalse();
	}

	/// <summary>
	/// 選択肢の表示名が見本の日付と曜日の名前になり、「自動」には設定で置き換える前の値が添えられることを検証します。
	/// </summary>
	[Fact]
	public void DateOptions_ShowSamplesAndUncustomizedAutomaticValue() {
		using var _ = new TestCultureScope("en-US");
		CultureInfo.CurrentCulture = AppCultureResolver.Customize(CultureInfo.CurrentCulture, "dd.MM.yyyy", DayOfWeek.Monday);
		using var vm = new LanguageConfigPageViewModel(new LanguageConfigModel(), new StubStringProvider());

		vm.DateFormatOptions[0].DisplayName.ShouldContain("12/31/2026");
		vm.DateFormatOptions.Skip(1).Select(x => x.DisplayName).ShouldBe([
			"2026/12/31",
			"2026-12-31",
			"2026.12.31",
			"31/12/2026",
			"31-12-2026",
			"31.12.2026",
			"12/31/2026",
		]);
		vm.FirstDayOfWeekOptions[0].DisplayName.ShouldContain("Sunday");
		vm.FirstDayOfWeekOptions.Skip(1).Select(x => x.DisplayName).ShouldBe(
			["Sunday", "Monday", "Tuesday", "Wednesday", "Thursday", "Friday", "Saturday"]);
	}
}