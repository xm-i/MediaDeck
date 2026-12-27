using MediaDeck.Composition.Utils;
using Shouldly;

namespace MediaDeck.Core.Tests.Composition;

/// <summary>
/// <see cref="FFMpegFolderPathResolver"/> の単体テスト。
/// </summary>
public sealed class FFMpegFolderPathResolverTests {
	private const string DefaultFolder = @"C:\Apps\MediaDeck\Assets";

	/// <summary>
	/// 設定が空欄のときは既定のフォルダを使い、切り替え扱いにしないことを検証します。
	/// </summary>
	/// <param name="configured">設定値。</param>
	[Theory]
	[InlineData(null)]
	[InlineData("")]
	[InlineData("   ")]
	public void Resolve_Empty_ReturnsDefaultWithoutFallback(string? configured) {
		var result = FFMpegFolderPathResolver.Resolve(configured, DefaultFolder, _ => false);

		result.FolderPath.ShouldBe(DefaultFolder);
		result.IsFallback.ShouldBeFalse();
	}

	/// <summary>
	/// 指定したフォルダに FFmpeg があればそのフォルダを使うことを検証します。
	/// </summary>
	[Fact]
	public void Resolve_ConfiguredFolderHasFFMpeg_ReturnsConfigured() {
		var result = FFMpegFolderPathResolver.Resolve(@"D:\Tools\ffmpeg\bin", DefaultFolder, _ => true);

		result.FolderPath.ShouldBe(@"D:\Tools\ffmpeg\bin");
		result.IsFallback.ShouldBeFalse();
	}

	/// <summary>
	/// 指定したフォルダに FFmpeg が無いときは既定のフォルダへ切り替えることを検証します（アプリのフォルダを移動した場合など）。
	/// </summary>
	[Fact]
	public void Resolve_ConfiguredFolderMissing_FallsBackToDefault() {
		var result = FFMpegFolderPathResolver.Resolve(@"C:\OldPlace\MediaDeck\Assets", DefaultFolder, _ => false);

		result.FolderPath.ShouldBe(DefaultFolder);
		result.IsFallback.ShouldBeTrue();
	}

	/// <summary>
	/// 古いバージョンが自動保存した既定値（現在の既定と同じパス、または FFmpeg の無い Assets フォルダ）を見分けられることを検証します。
	/// </summary>
	/// <param name="configured">設定値。</param>
	/// <param name="hasFFMpeg">そのフォルダに FFmpeg があるかどうか。</param>
	/// <param name="expected">空欄へ戻すべきかどうか。</param>
	[Theory]
	[InlineData(DefaultFolder, true, true)]
	[InlineData(@"c:\apps\mediadeck\assets\", true, true)]
	[InlineData(@"C:\OldPlace\MediaDeck\Assets", false, true)]
	[InlineData(@"C:\OldPlace\MediaDeck\Assets\", false, true)]
	[InlineData(@"C:\OldPlace\MediaDeck\Assets", true, false)]
	[InlineData(@"D:\Tools\ffmpeg\bin", false, false)]
	[InlineData(@"D:\Tools\ffmpeg\bin", true, false)]
	[InlineData("", false, false)]
	public void IsLegacyDefaultPath_DetectsAutoSavedDefault(string configured, bool hasFFMpeg, bool expected) {
		FFMpegFolderPathResolver.IsLegacyDefaultPath(configured, DefaultFolder, _ => hasFFMpeg).ShouldBe(expected);
	}

	/// <summary>
	/// 付属のフォルダと同じファイル名（同じバージョン）の DLL と、ffmpeg.exe・ffprobe.exe がそろっているときだけ足りないファイルが無いことを検証します。
	/// </summary>
	[Fact]
	public void GetMissingFiles_RequiresExecutablesAndSameVersionLibraries() {
		string[] bundledFiles = [
			"ffmpeg.exe", "ffprobe.exe",
			"avcodec-63.dll", "avdevice-63.dll", "avfilter-12.dll", "avformat-63.dll", "avutil-61.dll", "swresample-7.dll", "swscale-10.dll",
		];
		using var bundled = new TempFolder(bundledFiles);
		using var target = new TempFolder(bundledFiles);

		FFMpegFolderPathResolver.GetMissingFiles(target.Path, bundled.Path).ShouldBeEmpty();

		TestFiles.Delete(System.IO.Path.Combine(target.Path, "ffprobe.exe"));
		TestFiles.Move(System.IO.Path.Combine(target.Path, "avcodec-63.dll"), System.IO.Path.Combine(target.Path, "avcodec-61.dll"));
		TestFiles.Delete(System.IO.Path.Combine(target.Path, "swscale-10.dll"));

		FFMpegFolderPathResolver.GetMissingFiles(target.Path, bundled.Path).ShouldBe(["ffprobe.exe", "avcodec-63.dll", "swscale-10.dll"]);
	}

	/// <summary>
	/// 付属のフォルダに DLL が無いときは、名前が合う DLL があればよいとすることを検証します。
	/// </summary>
	[Fact]
	public void GetMissingFiles_WithoutBundledLibraries_AcceptsAnyVersion() {
		using var bundled = new TempFolder();
		using var target = new TempFolder(
			"ffmpeg.exe", "ffprobe.exe",
			"avcodec-61.dll", "avdevice-61.dll", "avfilter-10.dll", "avformat-61.dll", "avutil-59.dll", "swresample-5.dll", "swscale-backup.dll");

		FFMpegFolderPathResolver.GetMissingFiles(target.Path, bundled.Path).ShouldBe(["swscale-*.dll"]);
	}

	/// <summary>
	/// 存在しないフォルダではすべてのファイルが足りないと判定することを検証します。
	/// </summary>
	[Fact]
	public void GetMissingFiles_FolderDoesNotExist_ReportsEverything() {
		using var bundled = new TempFolder("ffmpeg.exe", "ffprobe.exe", "avcodec-63.dll");
		var missingFolder = System.IO.Path.Combine(bundled.Path, "nowhere");

		var missing = FFMpegFolderPathResolver.GetMissingFiles(missingFolder, bundled.Path);

		missing.ShouldContain("ffmpeg.exe");
		missing.ShouldContain("ffprobe.exe");
		missing.ShouldContain("avcodec-63.dll");
		missing.ShouldContain("swscale-*.dll");
		missing.Count.ShouldBe(9);
	}

	/// <summary>
	/// テスト用の一時フォルダ。破棄時に削除します。
	/// </summary>
	private sealed class TempFolder : IDisposable {
		/// <summary>
		/// 指定したファイル名の空ファイルを置いた一時フォルダを作ります。
		/// </summary>
		/// <param name="fileNames">置くファイル名。</param>
		public TempFolder(params string[] fileNames) {
			this.Path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "FFMpegFolderPathResolverTests_" + Guid.NewGuid().ToString("N"));
			Directory.CreateDirectory(this.Path);
			foreach (var name in fileNames) {
				File.WriteAllBytes(System.IO.Path.Combine(this.Path, name), []);
			}
		}

		/// <summary>
		/// フォルダのパス。
		/// </summary>
		public string Path {
			get;
		}

		/// <inheritdoc />
		public void Dispose() {
			TestFiles.DeleteDirectory(this.Path);
		}
	}
}