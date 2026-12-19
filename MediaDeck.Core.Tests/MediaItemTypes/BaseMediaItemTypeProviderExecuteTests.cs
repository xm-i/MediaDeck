using MediaDeck.Composition.Interfaces;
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
	/// 起動するプログラムが指定されていて、起動引数に開始位置のプレースホルダーがある場合だけ、開始位置を渡せると判定することを検証します。
	/// </summary>
	/// <param name="path">起動するプログラムのパス。</param>
	/// <param name="args">起動引数のテンプレート。</param>
	/// <param name="expected">期待する判定結果。</param>
	[Theory]
	[InlineData(@"C:\Tools\mpv.exe", "--start={seconds} {path}", true)]
	[InlineData(@"C:\Tools\mpc-hc64.exe", "{path} /start {ms}", true)]
	[InlineData(@"C:\Tools\mpv.exe", "{path}", false)]
	[InlineData(@"C:\Tools\mpv.exe", "", false)]
	[InlineData("", "--start={seconds} {path}", false)]
	public async Task CanPassStartTime_RequiresProgramPathAndStartTimePlaceholder(string path, string args, bool expected) {
		var services = new ServiceCollection();
		MediaDeck.Composition.DIRegistration.AddGeneratedServices(services);
		services.AddSingleton<IStringProvider, StubStringProvider>();
		await using var sp = services.BuildServiceProvider();
		var config = sp.GetRequiredService<MediaDeck.Composition.Stores.Config.Model.ConfigModel>();
		var provider = new MediaDeck.MediaItemTypes.Video.VideoMediaItemTypeProvider(config);
		var program = new MediaDeck.MediaItemTypes.Base.Models.DefaultExecutionProgramObjectModel();
		program.Path.Value = path;
		program.Args.Value = args;

		provider.CanPassStartTime(program).ShouldBe(expected);
	}
}