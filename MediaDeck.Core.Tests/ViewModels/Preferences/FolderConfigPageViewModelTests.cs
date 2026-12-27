using MediaDeck.Composition.Interfaces.Services;
using MediaDeck.Composition.Stores.Config.Model;
using MediaDeck.ViewModels.Preferences.Config;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using R3;
using Shouldly;

namespace MediaDeck.Core.Tests.ViewModels.Preferences;

/// <summary>
/// <see cref="FolderConfigPageViewModel"/> の単体テスト。
/// </summary>
public sealed class FolderConfigPageViewModelTests {
	private const string DefaultFolder = @"C:\Apps\MediaDeck\Assets";
	private const string ValidFolder = @"D:\Tools\ffmpeg\bin";

	/// <summary>
	/// 入力したフォルダが設定へ反映され、画面を開いたときから変わったときだけ再起動を案内することを検証します。
	/// </summary>
	[Fact]
	public void FFMpegFolderPath_WritesConfigAndTogglesRestartNotice() {
		var config = new PathConfigModel();
		using var vm = CreateViewModel(config, new Mock<IFilePickerService>());

		vm.IsRestartRequired.Value.ShouldBeFalse();
		vm.DefaultFFMpegFolderPath.ShouldBe(DefaultFolder);

		vm.FFMpegFolderPath.Value = "  " + ValidFolder + "  ";
		config.FFMpegFolderPath.Value.ShouldBe(ValidFolder);
		vm.IsRestartRequired.Value.ShouldBeTrue();

		vm.ResetFFMpegFolderCommand.Execute(Unit.Default);
		vm.FFMpegFolderPath.Value.ShouldBe(string.Empty);
		config.FFMpegFolderPath.Value.ShouldBe(string.Empty);
		vm.IsRestartRequired.Value.ShouldBeFalse();
	}

	/// <summary>
	/// FFmpeg の無いフォルダを指定したときだけ警告を出し、空欄（既定）では出さないことを検証します。
	/// </summary>
	/// <returns>非同期処理を表すタスク。</returns>
	[Fact]
	public async Task IsFFMpegFolderMissing_TrueOnlyForFolderWithoutFFMpeg() {
		var config = new PathConfigModel();
		using var vm = CreateViewModel(config, new Mock<IFilePickerService>());

		vm.FFMpegFolderPath.Value = @"E:\Nowhere";
		await WaitUntilAsync(() => vm.IsFFMpegFolderMissing.Value);
		vm.FFMpegMissingFilesMessage.Value.ShouldNotBeEmpty();

		vm.FFMpegFolderPath.Value = ValidFolder;
		await WaitUntilAsync(() => !vm.IsFFMpegFolderMissing.Value);

		vm.FFMpegFolderPath.Value = @"E:\Nowhere";
		await WaitUntilAsync(() => vm.IsFFMpegFolderMissing.Value);

		vm.FFMpegFolderPath.Value = string.Empty;
		await WaitUntilAsync(() => !vm.IsFFMpegFolderMissing.Value);
		vm.FFMpegMissingFilesMessage.Value.ShouldBe(string.Empty);
	}

	/// <summary>
	/// 参照ボタンで選んだフォルダが設定され、キャンセルしたときは変わらないことを検証します。
	/// </summary>
	/// <returns>非同期処理を表すタスク。</returns>
	[Fact]
	public async Task BrowseFFMpegFolderCommand_SetsPickedFolderAndIgnoresCancel() {
		var config = new PathConfigModel();
		var picker = new Mock<IFilePickerService>();
		picker.SetupSequence(x => x.PickFolderAsync(It.IsAny<object?>()))
			.ReturnsAsync(ValidFolder)
			.ReturnsAsync((string?)null);
		using var vm = CreateViewModel(config, picker);

		vm.BrowseFFMpegFolderCommand.Execute(Unit.Default);
		await WaitUntilAsync(() => config.FFMpegFolderPath.Value == ValidFolder);

		vm.BrowseFFMpegFolderCommand.Execute(Unit.Default);
		await WaitUntilAsync(() => picker.Invocations.Count == 2);
		config.FFMpegFolderPath.Value.ShouldBe(ValidFolder);
	}

	/// <summary>
	/// テスト用の ViewModel を作ります。<see cref="ValidFolder"/> だけに FFmpeg があるものとして扱います。
	/// </summary>
	/// <param name="config">パス設定モデル。</param>
	/// <param name="picker">フォルダ選択サービスのモック。</param>
	/// <returns>作成した ViewModel。</returns>
	private static FolderConfigPageViewModel CreateViewModel(PathConfigModel config, Mock<IFilePickerService> picker) {
		return new FolderConfigPageViewModel(
			config,
			picker.Object,
			new StubStringProvider(),
			NullLogger<FolderConfigPageViewModel>.Instance,
			DefaultFolder,
			path => path == ValidFolder ? Array.Empty<string>() : ["ffmpeg.exe"]);
	}

	/// <summary>
	/// 条件が満たされるまで待ちます。一定時間内に満たされなければ失敗させます。
	/// </summary>
	/// <param name="condition">待つ条件。</param>
	/// <returns>非同期処理を表すタスク。</returns>
	private static async Task WaitUntilAsync(Func<bool> condition) {
		var deadline = DateTime.UtcNow + TestTimeouts.Wait;
		while (!condition()) {
			if (DateTime.UtcNow > deadline) {
				throw new TimeoutException("条件が満たされませんでした。");
			}
			await Task.Delay(10);
		}
	}
}