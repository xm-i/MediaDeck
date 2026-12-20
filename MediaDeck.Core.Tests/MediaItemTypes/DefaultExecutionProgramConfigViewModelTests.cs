using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Stores.Config.Model;
using MediaDeck.MediaItemTypes.Base.Models;
using MediaDeck.MediaItemTypes.Base.ViewModels;
using Microsoft.Extensions.DependencyInjection;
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
		using var viewModel = new DefaultExecutionProgramConfigViewModel(new ExecutionConfigModel(sp));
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
		using var viewModel = new DefaultExecutionProgramConfigViewModel(new ExecutionConfigModel(sp));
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
		using var viewModel = new DefaultExecutionProgramConfigViewModel(new ExecutionConfigModel(sp));
		viewModel.Initialize(new DefaultExecutionProgramObjectModel { MediaType = mediaType });

		viewModel.SupportsPositionArgs.ShouldBe(expected);
	}

	/// <summary>
	/// 起動引数が設定されているのに <c>{path}</c> がない場合だけエラー表示の状態になり、書き換えると追従することを検証します。
	/// 空欄の場合はパスが自動的に渡されるため、エラーにしません。
	/// </summary>
	[Fact]
	public void IsArgsMissingPath_FollowsArgs() {
		using var sp = new ServiceCollection().BuildServiceProvider();
		using var viewModel = new DefaultExecutionProgramConfigViewModel(new ExecutionConfigModel(sp));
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
		using var viewModel = new DefaultExecutionProgramConfigViewModel(new ExecutionConfigModel(sp));
		viewModel.Initialize(new DefaultExecutionProgramObjectModel { MediaType = MediaType.Video });

		viewModel.IsPositionArgsMissingPath.Value.ShouldBeFalse();

		viewModel.PositionArgs.Value = "--start={seconds}";
		viewModel.IsPositionArgsMissingPath.Value.ShouldBeTrue();

		viewModel.PositionArgs.Value = "--start={seconds} {path}";
		viewModel.IsPositionArgsMissingPath.Value.ShouldBeFalse();
	}
}