using MediaDeck.Common.Utilities;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Exceptions;
using MediaDeck.Composition.Interfaces;
using MediaDeck.Composition.Interfaces.MediaItemTypes.Models;
using MediaDeck.MediaItemTypes.Base.Models;
using MediaDeck.MediaItemTypes.FolderGroup;
using MediaDeck.MediaItemTypes.FolderGroup.Models;
using MediaDeck.MediaItemTypes.Image;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace MediaDeck.Core.Tests.MediaItemTypes;

/// <summary>
/// <see cref="MediaDeck.MediaItemTypes.Base.BaseMediaItemTypeProvider.ExecuteAsync"/> の単体テスト。
/// </summary>
public class BaseMediaItemTypeProviderExecuteTests {
	/// <summary>
	/// 実行対象のファイルが存在しない場合、シェルを呼び出す前に <see cref="FileNotFoundException"/> を送出し、
	/// 例外にパスが含まれることを検証します（以前は Process.Start のフォールバックで Win32Exception となりアプリが終了していた）。
	/// </summary>
	[Fact]
	public async Task ExecuteAsync_WhenFileDoesNotExist_ThrowsFileNotFoundException() {
		var services = new ServiceCollection();
		MediaDeck.Composition.DIRegistration.AddGeneratedServices(services);
		services.AddSingleton<IStringProvider, StubStringProvider>();
		await using var sp = services.BuildServiceProvider();
		var config = sp.GetRequiredService<MediaDeck.Composition.Stores.Config.Model.ConfigModel>();
		var provider = new ImageMediaItemTypeProvider(config);
		var missingPath = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString(), "missing.jpg");

		var ex = await Should.ThrowAsync<FileNotFoundException>(async () => await provider.ExecuteAsync(missingPath, sp));

		ex.FileName.ShouldBe(missingPath);
	}

	/// <summary>
	/// <c>I</c> の小文字が <c>i</c> にならない言語（トルコ語）でも、大文字の拡張子を対象と判定することを検証します。
	/// </summary>
	[Fact]
	public async Task IsTargetPath_IgnoresCaseRegardlessOfCulture() {
		var services = new ServiceCollection();
		MediaDeck.Composition.DIRegistration.AddGeneratedServices(services);
		services.AddSingleton<IStringProvider, StubStringProvider>();
		await using var sp = services.BuildServiceProvider();
		var config = sp.GetRequiredService<MediaDeck.Composition.Stores.Config.Model.ConfigModel>();
		var provider = new ImageMediaItemTypeProvider(config);
		var previous = System.Globalization.CultureInfo.CurrentCulture;
		try {
			System.Globalization.CultureInfo.CurrentCulture = new System.Globalization.CultureInfo("tr-TR");

			provider.IsTargetPath("PHOTO.GIF").ShouldBeTrue();
			provider.IsTargetPath("photo.gif").ShouldBeTrue();
			provider.IsTargetPath("photo.txt").ShouldBeFalse();
		} finally {
			System.Globalization.CultureInfo.CurrentCulture = previous;
		}
	}

	/// <summary>
	/// 利用者に見せる名前には、付けた名前、なければプログラムのファイル名を使い、どちらもないときは空にすることを検証します。
	/// </summary>
	/// <param name="name">付けた名前。</param>
	/// <param name="fileName">プログラムのファイル名。パスを入れていない場合は null。</param>
	/// <param name="expected">期待する名前。</param>
	[Theory]
	[InlineData("動画プレーヤー", "mpv.exe", "動画プレーヤー")]
	[InlineData(" ", "mpv.exe", "mpv.exe")]
	[InlineData("", null, "")]
	public void GetDisplayName_FallsBackToFileName(string name, string? fileName, string expected) {
		var program = new DefaultExecutionProgramObjectModel();
		program.Name.Value = name;
		program.Path.Value = fileName is null ? null! : Path.Combine(Path.GetTempPath(), fileName);

		((IExecutionProgramObjectModel)program).GetDisplayName().ShouldBe(expected);
	}

	/// <summary>
	/// パスを入れていないプログラムを、起動するプログラムが設定されていないものとして判定することを検証します。
	/// </summary>
	/// <param name="path">起動するプログラムのパス。追加したばかりの場合は null。</param>
	/// <param name="expected">期待する判定結果。</param>
	[Theory]
	[InlineData(null, false)]
	[InlineData(" ", false)]
	[InlineData(@"C:\Tools\mpv.exe", true)]
	public void HasPath_IsFalseWhenPathIsBlank(string? path, bool expected) {
		var program = new DefaultExecutionProgramObjectModel();
		program.Path.Value = path!;

		program.HasPath.ShouldBe(expected);
	}

	/// <summary>
	/// 設定がない場合と「MediaDeck 内で開く」の場合は内部ビューアで開き、外部プログラムの場合は開かないと判定することを検証します。
	/// 引数に実行プログラムを渡さない場合は、既定のプログラムで判定します。
	/// </summary>
	[Fact]
	public async Task OpensInViewer_FollowsDefaultProgram() {
		var services = new ServiceCollection();
		MediaDeck.Composition.DIRegistration.AddGeneratedServices(services);
		services.AddSingleton<IStringProvider, StubStringProvider>();
		await using var sp = services.BuildServiceProvider();
		var config = sp.GetRequiredService<MediaDeck.Composition.Stores.Config.Model.ConfigModel>();
		var provider = new ImageMediaItemTypeProvider(config);
		provider.OpensInViewer().ShouldBeTrue("設定がないとき");

		var program = new DefaultExecutionProgramObjectModel { MediaType = MediaType.Image };
		program.Path.Value = @"C:\Tools\tool.exe";
		program.PositionArgs.Value = "{path}";
		program.IsDefault.Value = true;
		config.ExecutionConfig.ExecutionPrograms.Add(program);
		provider.OpensInViewer().ShouldBeFalse("外部プログラムが既定のとき");

		program.ExecutionType.Value = ExecutionType.Internal;
		provider.OpensInViewer().ShouldBeTrue("MediaDeck 内が既定のとき");
		provider.OpensInViewer(program).ShouldBeTrue();
		provider.CanPassStartPosition(program).ShouldBeFalse();
	}

	/// <summary>
	/// 起動するプログラムが指定されていて、位置を指定して開くときの引数が設定されている場合だけ、開始位置を渡せると判定することを検証します。
	/// </summary>
	/// <param name="path">起動するプログラムのパス。</param>
	/// <param name="positionArgs">位置を指定して開くときの引数。</param>
	/// <param name="expected">期待する判定結果。</param>
	[Theory]
	[InlineData(@"C:\Tools\mpv.exe", "--start={seconds} {path}", true)]
	[InlineData(@"C:\Tools\mpc-hc64.exe", "{path} /start {ms}", true)]
	[InlineData(@"C:\Tools\mpv.exe", "", false)]
	[InlineData(@"C:\Tools\mpv.exe", "   ", false)]
	[InlineData("", "--start={seconds} {path}", false)]
	public async Task CanPassStartPosition_RequiresProgramPathAndPositionArgs(string path, string positionArgs, bool expected) {
		var services = new ServiceCollection();
		MediaDeck.Composition.DIRegistration.AddGeneratedServices(services);
		services.AddSingleton<IStringProvider, StubStringProvider>();
		await using var sp = services.BuildServiceProvider();
		var config = sp.GetRequiredService<MediaDeck.Composition.Stores.Config.Model.ConfigModel>();
		var provider = new MediaDeck.MediaItemTypes.Video.VideoMediaItemTypeProvider(config);
		var program = new DefaultExecutionProgramObjectModel();
		program.Path.Value = path;
		program.Args.Value = "--start={seconds} {path}";
		program.PositionArgs.Value = positionArgs;

		provider.CanPassStartPosition(program).ShouldBe(expected);
	}

	/// <summary>
	/// 開始位置を指定した場合は位置を指定して開くときの引数を、指定しない場合は通常の起動引数を使うことを検証します。
	/// </summary>
	[Fact]
	public void BuildArguments_UsesPositionArgsOnlyWithStartTime() {
		var filePath = Path.Combine(Path.GetTempPath(), "movie.mp4");
		var program = new DefaultExecutionProgramObjectModel();
		program.Args.Value = "--fullscreen {path}";
		program.PositionArgs.Value = "--fullscreen --start={seconds} {path}";

		program.BuildArguments(filePath, null).ShouldBe($"--fullscreen \"{filePath}\"");
		program.BuildArguments(filePath, StartPosition.FromTime(TimeSpan.FromSeconds(83.5))).ShouldBe($"--fullscreen --start=83.5 \"{filePath}\"");
	}

	/// <summary>
	/// 位置を指定して開くときの引数が空の場合は、開始位置があっても通常の起動引数を使うことを検証します。
	/// 古い設定ファイルのように通常の起動引数が null の場合も、ファイルのパスだけを渡すことを検証します。
	/// </summary>
	[Fact]
	public void BuildArguments_WithoutPositionArgs_FallsBackToArgs() {
		var filePath = Path.Combine(Path.GetTempPath(), "movie.mp4");
		var program = new DefaultExecutionProgramObjectModel();

		program.BuildArguments(filePath, StartPosition.FromTime(TimeSpan.FromSeconds(10))).ShouldBe($"\"{filePath}\"");

		program.Args.Value = "{path} --loop";
		program.BuildArguments(filePath, StartPosition.FromTime(TimeSpan.FromSeconds(10))).ShouldBe($"\"{filePath}\" --loop");
	}

	/// <summary>
	/// 通常の起動引数が設定されているのに <c>{path}</c> がない場合、起動引数を組み立てずに例外を送出し、
	/// 例外にプログラムの名前が入ることを検証します。名前が空の場合はプログラムのファイル名を使います。
	/// </summary>
	/// <param name="name">プログラムの名前。</param>
	/// <param name="expectedName">例外に入る名前。</param>
	[Theory]
	[InlineData("mpv", "mpv")]
	[InlineData("", "mpv.exe")]
	public void BuildArguments_ArgsWithoutPath_ThrowsMissingPathPlaceholderException(string name, string expectedName) {
		var filePath = Path.Combine(Path.GetTempPath(), "movie.mp4");
		var program = new DefaultExecutionProgramObjectModel();
		program.Name.Value = name;
		program.Path.Value = Path.Combine(Path.GetTempPath(), "mpv.exe");
		program.Args.Value = "--fullscreen";

		var ex = Should.Throw<MissingPathPlaceholderException>(() => program.BuildArguments(filePath, null));

		ex.ProgramName.ShouldBe(expectedName);
	}

	/// <summary>
	/// 位置を指定して開くときの引数に <c>{path}</c> がない場合、開始位置を指定したときだけ例外を送出し、
	/// 通常どおり開くときは通常の起動引数を使えることを検証します。
	/// </summary>
	[Fact]
	public void BuildArguments_PositionArgsWithoutPath_ThrowsOnlyWithStartTime() {
		var filePath = Path.Combine(Path.GetTempPath(), "movie.mp4");
		var program = new DefaultExecutionProgramObjectModel();
		program.Args.Value = "--fullscreen {path}";
		program.PositionArgs.Value = "--start={seconds}";

		program.BuildArguments(filePath, null).ShouldBe($"--fullscreen \"{filePath}\"");
		Should.Throw<MissingPathPlaceholderException>(() => program.BuildArguments(filePath, StartPosition.FromTime(TimeSpan.FromSeconds(10))));
	}

	/// <summary>
	/// 起動引数に <c>{path}</c> がない場合、実行対象のファイルが存在しても外部プログラムを起動せずに例外を送出することを検証します。
	/// </summary>
	[Fact]
	public async Task ExecuteAsync_WhenArgsMissingPath_ThrowsWithoutLaunching() {
		var services = new ServiceCollection();
		MediaDeck.Composition.DIRegistration.AddGeneratedServices(services);
		services.AddSingleton<IStringProvider, StubStringProvider>();
		await using var sp = services.BuildServiceProvider();
		var config = sp.GetRequiredService<MediaDeck.Composition.Stores.Config.Model.ConfigModel>();
		var provider = new ImageMediaItemTypeProvider(config);
		var filePath = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid()}.jpg");
		await File.WriteAllBytesAsync(filePath, []);
		try {
			var program = new DefaultExecutionProgramObjectModel();
			program.Name.Value = "viewer";
			program.Path.Value = Path.Combine(Path.GetTempPath(), "viewer.exe");
			program.Args.Value = "/fullscreen";

			var ex = await Should.ThrowAsync<MissingPathPlaceholderException>(async () => await provider.ExecuteAsync(filePath, sp, program));

			ex.ProgramName.ShouldBe("viewer");
		} finally {
			TestFiles.Delete(filePath);
		}
	}

	/// <summary>
	/// フォルダグループの外部起動で開始位置が指定された場合、基底の <see cref="MediaDeck.MediaItemTypes.Base.BaseMediaItemTypeProvider.ExecuteAsync"/> へ
	/// 開始位置が引き継がれることを検証します（<c>{path}</c> を含まない位置指定引数で外部起動前に例外となることで確認します）。
	/// </summary>
	[Fact]
	public async Task FolderGroupExecuteAsync_WhenExternal_ForwardsStartPositionToBase() {
		var services = new ServiceCollection();
		MediaDeck.Composition.DIRegistration.AddGeneratedServices(services);
		services.AddSingleton<IStringProvider, StubStringProvider>();
		await using var sp = services.BuildServiceProvider();
		var config = sp.GetRequiredService<MediaDeck.Composition.Stores.Config.Model.ConfigModel>();
		var provider = new FolderGroupMediaItemTypeProvider(config, sp);
		var dirPath = Path.Combine(Path.GetTempPath(), $"MediaDeck_FolderGroupExecute_{Guid.NewGuid():N}");
		Directory.CreateDirectory(dirPath);
		try {
			var program = new FolderGroupExecutionProgramObjectModel();
			program.Name.Value = "folder-viewer";
			program.Path.Value = Path.Combine(Path.GetTempPath(), "folder-viewer.exe");
			program.Args.Value = "--open {path}";
			program.PositionArgs.Value = "--page={page}";
			program.ExecutionType.Value = ExecutionType.External;

			var ex = await Should.ThrowAsync<MissingPathPlaceholderException>(async () =>
				await provider.ExecuteAsync(dirPath, sp, program, StartPosition.FromPage(2)));

			ex.ProgramName.ShouldBe("folder-viewer");
		} finally {
			TestFiles.DeleteDirectory(dirPath);
		}
	}
}