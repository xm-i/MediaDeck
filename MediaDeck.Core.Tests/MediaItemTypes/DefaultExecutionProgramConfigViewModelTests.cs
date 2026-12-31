using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces.Services;
using MediaDeck.Composition.Stores.Config.Model;
using MediaDeck.MediaItemTypes.Base.Models;
using MediaDeck.MediaItemTypes.Base.ViewModels;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using R3;
using Shouldly;

namespace MediaDeck.Core.Tests.MediaItemTypes;

/// <summary>
/// <see cref="DefaultExecutionProgramConfigViewModel"/> の単体テスト。
/// </summary>
public class DefaultExecutionProgramConfigViewModelTests {
	/// <summary>
	/// 位置を指定して開くときの引数の見本が、通常の起動引数と同じ内容になり、通常の起動引数を書き換えると追従することを検証します。
	/// </summary>
	[Fact]
	public void PositionArgsPlaceholder_FollowsArgs() {
		using var sp = new ServiceCollection().BuildServiceProvider();
		using var viewModel = new DefaultExecutionProgramConfigViewModel(new ExecutionConfigModel(sp), new Mock<IFilePickerService>().Object);
		var model = new DefaultExecutionProgramObjectModel { MediaType = MediaType.Video };
		model.Args.Value = "--fullscreen {path}";
		viewModel.Initialize(model);

		viewModel.PositionArgsPlaceholder.Value.ShouldBe("--fullscreen {path}");

		viewModel.Args.Value = "{path} --loop";
		viewModel.PositionArgsPlaceholder.Value.ShouldBe("{path} --loop");

		viewModel.Args.Value = string.Empty;
		viewModel.PositionArgsPlaceholder.Value.ShouldBe("{path}");
	}

	/// <summary>
	/// 位置を指定して開くときの引数を画面で書き換えると、設定のモデルに反映されることを検証します。
	/// </summary>
	[Fact]
	public void PositionArgs_WritesBackToModel() {
		using var sp = new ServiceCollection().BuildServiceProvider();
		using var viewModel = new DefaultExecutionProgramConfigViewModel(new ExecutionConfigModel(sp), new Mock<IFilePickerService>().Object);
		var model = new DefaultExecutionProgramObjectModel { MediaType = MediaType.Video };
		viewModel.Initialize(model);

		viewModel.PositionArgs.Value = "--start={seconds} {path}";

		model.PositionArgs.Value.ShouldBe("--start={seconds} {path}");
		model.HasPositionArgs.ShouldBeTrue();
	}

	/// <summary>
	/// 位置を指定して開くときの引数を設定できるのは、サムネイルの位置を持つ動画・PDF・アーカイブだけであることを検証します。
	/// </summary>
	/// <param name="mediaType">メディア種別。</param>
	/// <param name="expected">期待する結果。</param>
	[Theory]
	[InlineData(MediaType.Video, true)]
	[InlineData(MediaType.Pdf, true)]
	[InlineData(MediaType.Archive, true)]
	[InlineData(MediaType.Image, false)]
	[InlineData(MediaType.FolderGroup, false)]
	public void SupportsPositionArgs_OnlyForVideoPdfAndArchive(MediaType mediaType, bool expected) {
		using var sp = new ServiceCollection().BuildServiceProvider();
		using var viewModel = new DefaultExecutionProgramConfigViewModel(new ExecutionConfigModel(sp), new Mock<IFilePickerService>().Object);
		viewModel.Initialize(new DefaultExecutionProgramObjectModel { MediaType = mediaType });

		viewModel.SupportsPositionArgs.ShouldBe(expected);
	}

	/// <summary>
	/// 実行方法を「MediaDeck 内で開く」にすると、設定のモデルに反映され、外部プログラムの設定欄を隠すことを検証します。
	/// </summary>
	[Fact]
	public void ExecutionType_Internal_WritesBackAndHidesExternalSettings() {
		using var sp = new ServiceCollection().BuildServiceProvider();
		using var viewModel = new DefaultExecutionProgramConfigViewModel(new ExecutionConfigModel(sp), new Mock<IFilePickerService>().Object);
		var model = new DefaultExecutionProgramObjectModel { MediaType = MediaType.Video };
		viewModel.Initialize(model);
		(viewModel.IsExternal.Value, viewModel.IsInternal.Value, viewModel.ShowsPositionArgs.Value).ShouldBe((true, false, true));

		viewModel.ExecutionType.Value = ExecutionType.Internal;

		model.ExecutionType.Value.ShouldBe(ExecutionType.Internal);
		(viewModel.IsExternal.Value, viewModel.IsInternal.Value, viewModel.ShowsPositionArgs.Value).ShouldBe((false, true, false));
	}

	/// <summary>
	/// 起動引数が設定されているのに <c>{path}</c> がない場合だけエラー表示の状態になり、書き換えると追従することを検証します。
	/// 空欄の場合はパスが自動的に渡されるため、エラーにしません。
	/// </summary>
	[Fact]
	public void IsArgsMissingPath_FollowsArgs() {
		using var sp = new ServiceCollection().BuildServiceProvider();
		using var viewModel = new DefaultExecutionProgramConfigViewModel(new ExecutionConfigModel(sp), new Mock<IFilePickerService>().Object);
		var model = new DefaultExecutionProgramObjectModel { MediaType = MediaType.Video };
		model.Args.Value = "--fullscreen";
		viewModel.Initialize(model);

		viewModel.IsArgsMissingPath.Value.ShouldBeTrue();

		viewModel.Args.Value = "--fullscreen {path}";
		viewModel.IsArgsMissingPath.Value.ShouldBeFalse();

		viewModel.Args.Value = string.Empty;
		viewModel.IsArgsMissingPath.Value.ShouldBeFalse();
	}

	/// <summary>
	/// 位置を指定して開くときの引数も、設定されているのに <c>{path}</c> がない場合だけエラー表示の状態になることを検証します。
	/// </summary>
	[Fact]
	public void IsPositionArgsMissingPath_FollowsPositionArgs() {
		using var sp = new ServiceCollection().BuildServiceProvider();
		using var viewModel = new DefaultExecutionProgramConfigViewModel(new ExecutionConfigModel(sp), new Mock<IFilePickerService>().Object);
		viewModel.Initialize(new DefaultExecutionProgramObjectModel { MediaType = MediaType.Video });

		viewModel.IsPositionArgsMissingPath.Value.ShouldBeFalse();

		viewModel.PositionArgs.Value = "--start={seconds}";
		viewModel.IsPositionArgsMissingPath.Value.ShouldBeTrue();

		viewModel.PositionArgs.Value = "--start={seconds} {path}";
		viewModel.IsPositionArgsMissingPath.Value.ShouldBeFalse();
	}

	/// <summary>
	/// 実行ファイル選択でパスが返されたとき、ツール名が空ならファイル名（拡張子なし）が自動補完されることを検証します。
	/// </summary>
	[Fact]
	public async Task BrowseFileCommand_SetsPathAndFillsEmptyName() {
		var selectedPath = Path.Combine("tools", "vlc", "vlc.exe");
		var tcs = new TaskCompletionSource<string?>(TaskCreationOptions.RunContinuationsAsynchronously);
		var picker = new Mock<IFilePickerService>();
		picker.Setup(x => x.PickFileAsync(It.IsAny<IReadOnlyList<string>>(), null))
			.Returns(tcs.Task);

		using var sp = new ServiceCollection().BuildServiceProvider();
		using var viewModel = new DefaultExecutionProgramConfigViewModel(new ExecutionConfigModel(sp), picker.Object);
		var model = new DefaultExecutionProgramObjectModel { MediaType = MediaType.Video };
		viewModel.Initialize(model);

		// 名前はパスのあとに入るため、名前が入るまで待つ
		var nameUpdated = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
		using var subscription = viewModel.Name.Subscribe(value => {
			if (!string.IsNullOrEmpty(value)) {
				nameUpdated.TrySetResult();
			}
		});

		viewModel.BrowseFileCommand.Execute(Unit.Default);
		tcs.SetResult(selectedPath);
		await nameUpdated.Task.WaitAsync(TestTimeouts.Wait);

		viewModel.Path.Value.ShouldBe(selectedPath);
		viewModel.Name.Value.ShouldBe("vlc");
		model.Path.Value.ShouldBe(selectedPath);
		model.Name.Value.ShouldBe("vlc");
	}

	/// <summary>
	/// 既にツール名が入力されている場合はファイル選択後も名前を上書きせず、キャンセル時は既存値を保持することを検証します。
	/// </summary>
	[Fact]
	public async Task BrowseFileCommand_PreservesExistingNameAndHandlesCancel() {
		var selectedPath = Path.Combine("tools", "mpv", "mpv.exe");
		var firstPick = new TaskCompletionSource<string?>(TaskCreationOptions.RunContinuationsAsynchronously);
		var secondPick = new TaskCompletionSource<string?>(TaskCreationOptions.RunContinuationsAsynchronously);
		var callCount = 0;
		var picker = new Mock<IFilePickerService>();
		picker.Setup(x => x.PickFileAsync(It.IsAny<IReadOnlyList<string>>(), null))
			.Returns(() => Interlocked.Increment(ref callCount) == 1 ? firstPick.Task : secondPick.Task);

		using var sp = new ServiceCollection().BuildServiceProvider();
		using var viewModel = new DefaultExecutionProgramConfigViewModel(new ExecutionConfigModel(sp), picker.Object);
		var model = new DefaultExecutionProgramObjectModel { MediaType = MediaType.Video };
		model.Name.Value = "Custom Player";
		viewModel.Initialize(model);

		var pathUpdated = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
		using var subscription = viewModel.Path.Subscribe(value => {
			if (!string.IsNullOrEmpty(value)) {
				pathUpdated.TrySetResult(value);
			}
		});

		viewModel.BrowseFileCommand.Execute(Unit.Default);
		firstPick.SetResult(selectedPath);
		await pathUpdated.Task.WaitAsync(TestTimeouts.Wait);

		viewModel.Path.Value.ShouldBe(selectedPath);
		viewModel.Name.Value.ShouldBe("Custom Player");

		viewModel.BrowseFileCommand.Execute(Unit.Default);
		secondPick.SetResult(null);
		await secondPick.Task.WaitAsync(TestTimeouts.Wait);

		viewModel.Path.Value.ShouldBe(selectedPath);
		viewModel.Name.Value.ShouldBe("Custom Player");
	}
}