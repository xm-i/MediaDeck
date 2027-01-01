using ImageMagick;
using MediaDeck.Composition.Stores.Config.Model;
using MediaDeck.Composition.Stores.Config.Model.Objects;
using MediaDeck.Composition.Stores.State.Model.Objects;
using MediaDeck.Core.Services;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

using Shouldly;

namespace MediaDeck.Core.Tests.Models.Services;

public class FilePathServiceTests {
	private readonly FilePathService _sut;
	private readonly StubAppPathProvider _pathProvider = new();
	private readonly ConfigModel _config;

	public FilePathServiceTests() {
		var services = new ServiceCollection();

		services.AddSingleton<PathConfigModel>();
		services.AddSingleton<ExecutionConfigModel>();
		services.AddTransient<ExtensionObjectModel>();
		services.AddSingleton<ScanConfigModel>();
		services.AddSingleton<ThumbnailConfigModel>();
		services.AddSingleton<SearchConfigModel>();
		services.AddSingleton<EnvironmentConfigModel>();
		services.AddSingleton<UiConfigModel>();
		services.AddSingleton<WebViewerConfigModel>();
		services.AddSingleton<DisplayItemsConfigModel>();
		services.AddSingleton<FolderManagerConfigModel>();
		services.AddSingleton<SearchDefinitionsConfigModel>();
		services.AddSingleton<LanguageConfigModel>();
		services.AddSingleton<MediaDeck.Composition.Interfaces.IStringProvider, StubStringProvider>();
		services.AddSingleton<ConfigModel>();
		services.AddTransient<SortObject>(sp => new SortObject(sp));
		services.AddTransient<SortItemObject>();

		var provider = services.BuildServiceProvider();

		this._config = provider.GetRequiredService<ConfigModel>();
		this._sut = new FilePathService(this._config, this._pathProvider, NullLogger<FilePathService>.Instance);
	}

	/// <summary>
	/// 元の画像が、データの保存先の専用フォルダに元の拡張子で置かれ、削除できることを検証します。
	/// </summary>
	[Fact]
	public void ThumbnailSourceFile_UsesDedicatedFolderAndCanBeDeleted() {
		try {
			var relativePath = this._sut.GetThumbnailSourceRelativeFilePath("表紙.PNG");
			relativePath.ShouldMatch(@"\A[0-9a-f]{2}\\[0-9a-f]{30}\.png\z");
			var path = this._sut.GetThumbnailSourceAbsoluteFilePath(relativePath);
			path.ShouldBe(Path.Combine(this._pathProvider.BaseDirectory, "thumbnail-sources", relativePath));
			Directory.CreateDirectory(Path.GetDirectoryName(path)!);
			File.WriteAllBytes(path, [1]);

			this._sut.DeleteThumbnailSourceFile(relativePath);

			File.Exists(path).ShouldBeFalse();
			Should.NotThrow(() => this._sut.DeleteThumbnailSourceFile(relativePath));
			Should.NotThrow(() => this._sut.DeleteThumbnailSourceFile(null));
		} finally {
			this._pathProvider.Cleanup();
		}
	}

	/// <summary>
	/// 相対パスが GUID から作られ、末尾がサムネイルの中身に合ったものになることを検証します。
	/// </summary>
	/// <param name="format">サムネイルの形式</param>
	/// <param name="isTransparent">透明な部分があるかどうか</param>
	/// <param name="expectedSuffix">期待する末尾</param>
	[Theory]
	[InlineData(MagickFormat.WebP, false, ".webp")]
	[InlineData(MagickFormat.WebP, true, "-alpha.webp")]
	[InlineData(MagickFormat.Jpeg, false, ".jpg")]
	public void GetThumbnailRelativeFilePath_ShouldReturnGuidBasedPath(MagickFormat format, bool isTransparent, string expectedSuffix) {
		using var image = new MagickImage(isTransparent ? MagickColors.Transparent : MagickColors.Teal, 8, 8) { Format = format };

		// Act
		var result = this._sut.GetThumbnailRelativeFilePath(image.ToByteArray());

		// Assert
		result.ShouldEndWith(expectedSuffix);

		// Format should be: [2 chars]\[30 chars][suffix]
		// Guid without hyphens ("N") is 32 chars. Total length = 2 + 1 + 30 + suffix
		result.Length.ShouldBe(33 + expectedSuffix.Length);
		result.Substring(2, 1).ShouldBe(@"\");
	}

	[Fact]
	public void GetThumbnailAbsoluteFilePath_ShouldReturnCombinedPath() {
		// Arrange
		var relativePath = @"1a\bcdef0123456789abcdef0123456789.jpg";
		var size = this._config.ThumbnailConfig.ThumbnailSize.Value;
		var expectedBasePath = this._config.PathConfig.ThumbnailFolderPath.Value;
		var expectedAbsolutePath = Path.Combine(expectedBasePath, size.ToString(), relativePath);

		// Act
		var result = this._sut.GetThumbnailAbsoluteFilePath(relativePath);

		// Assert
		result.ShouldBe(expectedAbsolutePath);
	}

	[Fact]
	public void GetThumbnailAbsoluteFilePath_WithSpecifiedSize_ShouldReturnCombinedPath() {
		// Arrange
		var relativePath = @"1a\bcdef0123456789abcdef0123456789.jpg";
		var size = 128;
		var expectedBasePath = this._config.PathConfig.ThumbnailFolderPath.Value;
		var expectedAbsolutePath = Path.Combine(expectedBasePath, "128", relativePath);

		// Act
		var result = this._sut.GetThumbnailAbsoluteFilePath(relativePath, size);

		// Assert
		result.ShouldBe(expectedAbsolutePath);
	}

	[Fact]
	public void GetLargeThumbnailAbsoluteFilePath_ShouldReturnCombinedPath() {
		// Arrange
		var relativePath = @"1a\bcdef0123456789abcdef0123456789.jpg";
		var size = this._config.ThumbnailConfig.LargeThumbnailSize.Value;
		var expectedBasePath = this._config.PathConfig.ThumbnailFolderPath.Value;
		var expectedAbsolutePath = Path.Combine(expectedBasePath, "large", size.ToString(), relativePath);

		// Act
		var result = this._sut.GetLargeThumbnailAbsoluteFilePath(relativePath);

		// Assert
		result.ShouldBe(expectedAbsolutePath);
	}

	[Fact]
	public void GetLargeThumbnailAbsoluteFilePath_WithSpecifiedSize_ShouldReturnCombinedPath() {
		// Arrange
		var relativePath = @"1a\bcdef0123456789abcdef0123456789.jpg";
		var size = 1024;
		var expectedBasePath = this._config.PathConfig.ThumbnailFolderPath.Value;
		var expectedAbsolutePath = Path.Combine(expectedBasePath, "large", "1024", relativePath);

		// Act
		var result = this._sut.GetLargeThumbnailAbsoluteFilePath(relativePath, size);

		// Assert
		result.ShouldBe(expectedAbsolutePath);
	}

	/// <summary>
	/// 小さいサムネイルと大きいサムネイルのファイルが削除され、他のサイズのファイルは残ることを検証します。
	/// </summary>
	[Fact]
	public void DeleteThumbnailFiles_DeletesSmallAndLargeThumbnails() {
		var root = Path.Combine(Path.GetTempPath(), "FilePathServiceTests_" + Guid.NewGuid().ToString("N"));
		try {
			this._config.PathConfig.ThumbnailFolderPath.Value = root;
			var relativePath = this._sut.GetThumbnailRelativeFilePath([1]);
			var small = this._sut.GetThumbnailAbsoluteFilePath(relativePath, 300);
			var large = this._sut.GetLargeThumbnailAbsoluteFilePath(relativePath, 1920);
			var otherSize = this._sut.GetThumbnailAbsoluteFilePath(relativePath, 200);
			foreach (var path in new[] { small, large, otherSize }) {
				Directory.CreateDirectory(Path.GetDirectoryName(path)!);
				File.WriteAllBytes(path, [1]);
			}

			this._sut.DeleteThumbnailFiles(relativePath, 300, 1920);

			File.Exists(small).ShouldBeFalse();
			File.Exists(large).ShouldBeFalse();
			File.Exists(otherSize).ShouldBeTrue();
		} finally {
			if (Directory.Exists(root)) {
				TestFiles.DeleteDirectory(root);
			}
		}
	}

	/// <summary>
	/// 相対パスがない場合や、ファイルが存在しない場合に例外を送出しないことを検証します。
	/// </summary>
	[Fact]
	public void DeleteThumbnailFiles_MissingFiles_DoesNotThrow() {
		this._config.PathConfig.ThumbnailFolderPath.Value = Path.Combine(Path.GetTempPath(), "FilePathServiceTests_" + Guid.NewGuid().ToString("N"));

		Should.NotThrow(() => this._sut.DeleteThumbnailFiles(null, 300, 1920));
		Should.NotThrow(() => this._sut.DeleteThumbnailFiles(this._sut.GetThumbnailRelativeFilePath([1]), 300, 1920));
	}
}