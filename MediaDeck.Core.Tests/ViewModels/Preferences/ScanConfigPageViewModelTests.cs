using MediaDeck.Common.Base;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces;
using MediaDeck.Composition.Stores.Config.Model;
using MediaDeck.Composition.Stores.Config.Model.Objects;
using MediaDeck.ViewModels.Preferences.Config;
using Microsoft.Extensions.DependencyInjection;
using R3;
using Shouldly;

namespace MediaDeck.Core.Tests.ViewModels.Preferences;

/// <summary>
/// <see cref="ScanConfigModel"/> および <see cref="ScanConfigPageViewModel"/> の単体テスト。
/// </summary>
public sealed class ScanConfigPageViewModelTests : IDisposable {
	private readonly SynchronizationContext? _previousContext;

	/// <summary>
	/// <see cref="ScanConfigPageViewModelTests"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	public ScanConfigPageViewModelTests() {
		this._previousContext = SynchronizationContext.Current;
		SynchronizationContext.SetSynchronizationContext(new InlineSynchronizationContext());
	}

	/// <summary>
	/// <see cref="ScanConfigModel"/> の既定拡張子リストに重複がないことを検証します。
	/// </summary>
	[Fact]
	public void ScanConfigModel_DefaultExtensions_HaveNoDuplicates() {
		using var sp = CreateServiceProvider();
		var model = new ScanConfigModel(sp);

		var extensions = model.TargetExtensions.Select(x => x.Extension.Value).ToList();
		extensions.ShouldBeUnique(StringComparer.OrdinalIgnoreCase);
	}

	/// <summary>
	/// 読み取りに対応している WebP・PSD・カメラの RAW が、既定で画像として対象になることを検証します。
	/// </summary>
	/// <param name="extension">拡張子</param>
	[Theory]
	[InlineData(".webp")]
	[InlineData(".psd")]
	[InlineData(".arw")]
	[InlineData(".cr2")]
	[InlineData(".cr3")]
	[InlineData(".dng")]
	[InlineData(".nef")]
	[InlineData(".orf")]
	[InlineData(".pef")]
	[InlineData(".raf")]
	[InlineData(".rw2")]
	public void ScanConfigModel_DefaultExtensions_IncludeSupportedImageFormats(string extension) {
		using var sp = CreateServiceProvider();
		var model = new ScanConfigModel(sp);

		model.TargetExtensions.ShouldContain(x => x.Extension.Value == extension && x.MediaType.Value == MediaType.Image);
	}

	/// <summary>
	/// 拡張子の正規化・検証・重複検出・追加・削除とグループ件数の更新を検証します。
	/// </summary>
	[Fact]
	public void AddAndRemoveExtensions_NormalizesValidatesAndUpdatesGroups() {
		using var sp = CreateServiceProvider();
		var model = new ScanConfigModel(sp);
		var stringProvider = new CountFormattingStringProvider();
		using var vm = new ScanConfigPageViewModel(model, stringProvider);

		vm.ExtensionGroups.Select(g => g.MediaType).ShouldBe([
			MediaType.Image,
			MediaType.Video,
			MediaType.Pdf,
			MediaType.Archive,
		]);

		var imageGroup = vm.ExtensionGroups.Single(g => g.MediaType == MediaType.Image);
		IReadOnlyCollection<ExtensionChipViewModel> imageExtensions = imageGroup.Extensions;
		var initialImageCount = imageExtensions.Count;
		imageGroup.CountText.Value.ShouldBe($"{initialImageCount} ext");
		imageGroup.HasExtensions.Value.ShouldBeTrue();

		// 無効な入力
		vm.NewExtensionText.Value = "   ";
		vm.AddExtensionCommand.Execute(Unit.Default);
		vm.InputErrorMessage.Value.ShouldBe("ScanConfigPage_InvalidExtensionError");

		vm.NewExtensionText.Value = "bad/ext";
		vm.AddExtensionCommand.Execute(Unit.Default);
		vm.InputErrorMessage.Value.ShouldBe("ScanConfigPage_InvalidExtensionError");

		// 入力変更でエラーが消える
		vm.NewExtensionText.Value = "avif";
		vm.InputErrorMessage.Value.ShouldBe(string.Empty);

		// 正常追加（先頭ドット補完・小文字化・トリム・自動展開）
		imageGroup.IsExpanded.Value = false;
		vm.SelectedMediaType.Value = MediaType.Image;
		vm.NewExtensionText.Value = "  AVIF  ";
		vm.AddExtensionCommand.Execute(Unit.Default);

		vm.InputErrorMessage.Value.ShouldBe(string.Empty);
		vm.NewExtensionText.Value.ShouldBe(string.Empty);
		imageGroup.IsExpanded.Value.ShouldBeTrue();
		imageExtensions.Count.ShouldBe(initialImageCount + 1);
		imageGroup.Extensions.Any(x => x.Extension.Value == ".avif").ShouldBeTrue();
		imageGroup.CountText.Value.ShouldBe($"{initialImageCount + 1} ext");

		// 重複エラー（大文字小文字無視）
		vm.NewExtensionText.Value = ".AvIf";
		vm.AddExtensionCommand.Execute(Unit.Default);
		vm.InputErrorMessage.Value.ShouldBe("ScanConfigPage_DuplicateExtensionError");
		imageExtensions.Count.ShouldBe(initialImageCount + 1);

		// チップ削除と破棄確認
		var chip = imageGroup.Extensions.Single(x => x.Extension.Value == ".avif");
		chip.RemoveCommand.Execute(Unit.Default);

		imageExtensions.Count.ShouldBe(initialImageCount);
		chip.DisposeState.ShouldNotBe(DisposeState.NotDisposed);
		model.TargetExtensions.Any(x => x.Extension.Value == ".avif").ShouldBeFalse();
	}

	/// <summary>
	/// 既定外のメディアタイプに拡張子が既登録の場合、そのグループも表示され、全件削除するとグループが閉じることを検証します。
	/// </summary>
	[Fact]
	public void NonDefaultMediaTypeGroup_IsShownWhilePopulatedAndRemovedWhenEmpty() {
		using var sp = CreateServiceProvider();
		var model = new ScanConfigModel(sp);
		var customExt = model.AddTargetExtension(".custom", MediaType.Unknown);

		using var vm = new ScanConfigPageViewModel(model, new CountFormattingStringProvider());
		var unknownGroup = vm.ExtensionGroups.SingleOrDefault(g => g.MediaType == MediaType.Unknown);
		unknownGroup.ShouldNotBeNull();
		IReadOnlyCollection<ExtensionChipViewModel> unknownExtensions = unknownGroup.Extensions;
		unknownExtensions.Count.ShouldBe(1);

		model.RemoveTargetExtension(customExt);

		vm.ExtensionGroups.Any(g => g.MediaType == MediaType.Unknown).ShouldBeFalse();
		unknownGroup.DisposeState.ShouldNotBe(DisposeState.NotDisposed);
	}

	/// <summary>
	/// クラウドのみのファイルの扱いは、既定ではダウンロードせずに登録する設定で、選んだものを保存し、その説明を表示することを検証します。
	/// </summary>
	[Fact]
	public void SelectedCloudOnlyFileScanMode_UpdatesConfigAndDescription() {
		using var sp = CreateServiceProvider();
		var model = new ScanConfigModel(sp);
		using var vm = new ScanConfigPageViewModel(model, new CountFormattingStringProvider());

		vm.CloudOnlyFileScanModeOptions.Select(x => x.Value).ShouldBe([CloudOnlyFileScanMode.Exclude, CloudOnlyFileScanMode.RegisterWithoutDownload, CloudOnlyFileScanMode.Download]);
		vm.SelectedCloudOnlyFileScanMode.Value.ShouldNotBeNull().Value.ShouldBe(CloudOnlyFileScanMode.RegisterWithoutDownload);
		vm.CloudOnlyFileScanModeDescription.Value.ShouldBe("Config_Scan_CloudOnlyFileScanMode_RegisterWithoutDownload_Description");

		vm.SelectedCloudOnlyFileScanMode.Value = vm.CloudOnlyFileScanModeOptions.Single(x => x.Value == CloudOnlyFileScanMode.Download);

		model.CloudOnlyFileScanMode.Value.ShouldBe(CloudOnlyFileScanMode.Download);
		vm.CloudOnlyFileScanModeDescription.Value.ShouldBe("Config_Scan_CloudOnlyFileScanMode_Download_Description");

		// 画面が作り直されるときなどに選択が外れても、設定は変えない
		vm.SelectedCloudOnlyFileScanMode.Value = null;
		model.CloudOnlyFileScanMode.Value.ShouldBe(CloudOnlyFileScanMode.Download);
	}

	private static ServiceProvider CreateServiceProvider() {
		var services = new ServiceCollection();
		services.AddTransient<ExtensionObjectModel>();
		return services.BuildServiceProvider();
	}

	/// <inheritdoc />
	public void Dispose() {
		SynchronizationContext.SetSynchronizationContext(this._previousContext);
	}

	private sealed class CountFormattingStringProvider : IStringProvider {
		public string GetString(string key) {
			return key;
		}

		public string GetString(string key, params object?[] args) {
			return string.Format(key, args);
		}

		public string GetPluralString(string baseKey, long count, params object?[] args) {
			return $"{count} ext";
		}
	}

	private sealed class InlineSynchronizationContext : SynchronizationContext {
		public override void Post(SendOrPostCallback d, object? state) {
			d(state);
		}
	}
}