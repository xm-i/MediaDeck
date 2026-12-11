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
}