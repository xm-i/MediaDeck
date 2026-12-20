using System.Globalization;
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
}