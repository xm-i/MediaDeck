using MediaDeck.Composition.Constants;
using MediaDeck.ViewModels.Help;
using Shouldly;

namespace MediaDeck.Core.Tests.ViewModels.Help;

/// <summary>
/// <see cref="LicenseWindowViewModel"/> の単体テストクラス
/// </summary>
public sealed class LicenseWindowViewModelTests {
	/// <summary>
	/// 一覧の先頭に MediaDeck 本体の GPL-3.0-only ライセンスが、著作権表示・告知・ライセンス全文とともに表示されることを確認します。
	/// </summary>
	[Fact]
	public void Licenses_FirstEntryIsMediaDeckGplLicense() {
		// Act
		using var vm = new LicenseWindowViewModel();

		// Assert
		var appLicense = vm.Licenses[0];
		appLicense.LibraryName.ShouldBe("MediaDeck");
		appLicense.LicenseName.ShouldBe(LicenseWindowViewModel.AppLicenseName);
		appLicense.LicenseName.ShouldContain("GPL-3.0-only");
		appLicense.Url.ShouldBe(AppLinkConstants.RepositoryUrl);
		appLicense.LicenseText.ShouldStartWith(LicenseWindowViewModel.AppLicenseNotice);
		appLicense.LicenseText.ShouldContain("GNU GENERAL PUBLIC LICENSE");
		appLicense.LicenseText.ShouldContain("Version 3, 29 June 2007");
		appLicense.LicenseText.ShouldContain("TERMS AND CONDITIONS");
	}

	/// <summary>
	/// MediaDeck 本体のライセンスに続いて、サードパーティのライセンスもこれまでどおり表示されることを確認します。
	/// </summary>
	[Fact]
	public void Licenses_KeepsThirdPartyLicensesAfterAppLicense() {
		// Act
		using var vm = new LicenseWindowViewModel();

		// Assert
		vm.Licenses.Count.ShouldBeGreaterThan(1);
		vm.Licenses.Skip(1).ShouldContain(x => x.LibraryName == "FFmpeg");
		vm.Licenses.Skip(1).ShouldNotContain(x => x.LibraryName == "MediaDeck");
		vm.Licenses.ShouldAllBe(x => !string.IsNullOrWhiteSpace(x.LibraryName)
			&& !string.IsNullOrWhiteSpace(x.LicenseName)
			&& !string.IsNullOrWhiteSpace(x.Url)
			&& !string.IsNullOrWhiteSpace(x.LicenseText));
	}

	/// <summary>
	/// 画面を開いたときに MediaDeck 本体のライセンスが選択されていることを確認します。
	/// </summary>
	[Fact]
	public void Constructor_SelectsAppLicense() {
		// Act
		using var vm = new LicenseWindowViewModel();

		// Assert
		vm.SelectedLicense.Value.ShouldBe(vm.Licenses[0]);
		vm.SelectedLicense.Value!.LibraryName.ShouldBe("MediaDeck");
	}
}