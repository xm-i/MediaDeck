using System.Text.Json;
using MediaDeck.Common.Base;
using MediaDeck.Composition.Constants;

namespace MediaDeck.ViewModels.Help;

/// <summary>
/// ライセンス情報ウィンドウのViewModel
/// </summary>
[Inject(InjectServiceLifetime.Transient)]
public class LicenseWindowViewModel : ViewModelBase {
	/// <summary>
	/// MediaDeck 本体のライセンス全文（リポジトリの LICENSE）を埋め込んだリソースの名前
	/// </summary>
	internal const string AppLicenseResourceName = "MediaDeck.LICENSE.txt";

	/// <summary>
	/// MediaDeck 本体のライセンス名
	/// </summary>
	internal const string AppLicenseName = "GNU General Public License v3.0 only (GPL-3.0-only)";

	/// <summary>
	/// MediaDeck 本体の著作権表示と GPL-3.0-only で公開していることの告知
	/// </summary>
	internal const string AppLicenseNotice =
		"MediaDeck\n" +
		"Copyright (C) 2025-2026 xm-i\n" +
		"\n" +
		"This program is free software: you can redistribute it and/or modify it under the terms of the GNU General Public License as published by the Free Software Foundation, version 3.\n" +
		"\n" +
		"This program is distributed in the hope that it will be useful, but WITHOUT ANY WARRANTY; without even the implied warranty of MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE. See the GNU General Public License for more details.\n" +
		"\n" +
		"Source code: " + AppLinkConstants.RepositoryUrl + "\n";

	private static readonly Lazy<List<LicenseInfo>> _cachedLicenses = new(LoadLicenses);

	/// <summary>
	/// コンストラクタ
	/// </summary>
	public LicenseWindowViewModel() {
		this.Licenses = _cachedLicenses.Value;

		this.SelectedLicense = new BindableReactiveProperty<LicenseInfo?>().AddTo(this.CompositeDisposable);

		// 初期選択
		this.SelectedLicense.Value = this.Licenses.Count > 0 ? this.Licenses[0] : null;
	}

	/// <summary>
	/// ライセンス情報のリスト
	/// </summary>
	public IReadOnlyList<LicenseInfo> Licenses {
		get;
	}

	/// <summary>
	/// 選択されているライセンス情報
	/// </summary>
	public BindableReactiveProperty<LicenseInfo?> SelectedLicense {
		get;
	}

	/// <summary>
	/// 埋め込みリソースからライセンス情報を読み込みます。先頭は MediaDeck 本体のライセンスで、その後にサードパーティのライセンスが続きます。
	/// </summary>
	/// <returns>読み込まれたライセンス情報のリスト</returns>
	private static List<LicenseInfo> LoadLicenses() {
		var assembly = typeof(LicenseWindowViewModel).Assembly;
		var resourceName = assembly.GetManifestResourceNames()
			.FirstOrDefault(n => n.EndsWith("licenses.json", StringComparison.OrdinalIgnoreCase))
			?? throw new InvalidOperationException("licenses.json embedded resource not found.");

		using var stream = assembly.GetManifestResourceStream(resourceName)
			?? throw new InvalidOperationException($"Failed to load manifest resource stream for '{resourceName}'.");

		var thirdPartyLicenses = JsonSerializer.Deserialize(stream, LicenseJsonSerializerContext.Default.ListLicenseInfo)
			?? [];

		return [LoadAppLicense(), .. thirdPartyLicenses];
	}

	/// <summary>
	/// 埋め込みリソースから MediaDeck 本体のライセンス情報を読み込みます。
	/// </summary>
	/// <returns>MediaDeck 本体のライセンス情報</returns>
	private static LicenseInfo LoadAppLicense() {
		var assembly = typeof(LicenseWindowViewModel).Assembly;
		using var stream = assembly.GetManifestResourceStream(AppLicenseResourceName)
			?? throw new InvalidOperationException($"{AppLicenseResourceName} embedded resource not found.");
		using var reader = new StreamReader(stream);
		var licenseText = reader.ReadToEnd();

		return new LicenseInfo(
			"MediaDeck",
			AppLicenseName,
			AppLinkConstants.RepositoryUrl,
			AppLicenseNotice + "\n" + licenseText);
	}
}

/// <summary>
/// ライセンス情報
/// </summary>
/// <param name="LibraryName">ライブラリ名</param>
/// <param name="LicenseName">ライセンス名</param>
/// <param name="Url">URL</param>
/// <param name="LicenseText">ライセンス本文</param>
public record LicenseInfo(string LibraryName, string LicenseName, string Url, string LicenseText);