using System.Net;
using MediaDeck.Composition.Enum;
using MediaDeck.WebViewer.Media;
using MediaDeck.WebViewer.Network;
using MediaDeck.WebViewer.Server;
using MediaDeck.WebViewer.Services;
using Microsoft.AspNetCore.Connections;
using Microsoft.AspNetCore.Http;
using Shouldly;

namespace MediaDeck.Core.Tests.WebViewer;

/// <summary>
/// Web ビューアの接続元の判定・パスの判定・ファイル形式の判定・接続情報の作成の単体テスト。
/// </summary>
public sealed class WebViewerNetworkAndRoutesTests {
	/// <summary>
	/// LAN 内（プライベート・リンクローカル・ループバック）の接続元だけを許可することを検証します。
	/// </summary>
	/// <param name="address">接続元のアドレス</param>
	/// <param name="expected">許可される場合は true</param>
	[Theory]
	[InlineData("127.0.0.1", true)]
	[InlineData("::1", true)]
	[InlineData("10.1.2.3", true)]
	[InlineData("172.16.0.1", true)]
	[InlineData("172.31.255.255", true)]
	[InlineData("192.168.1.10", true)]
	[InlineData("169.254.10.20", true)]
	[InlineData("::ffff:192.168.1.10", true)]
	[InlineData("fe80::1", true)]
	[InlineData("fd12:3456:789a::1", true)]
	[InlineData("172.15.0.1", false)]
	[InlineData("172.32.0.1", false)]
	[InlineData("8.8.8.8", false)]
	[InlineData("100.64.0.1", false)]
	[InlineData("::ffff:8.8.8.8", false)]
	[InlineData("2001:4860:4860::8888", false)]
	public void IsLocalNetworkAddress_AllowsOnlyLocalNetwork(string address, bool expected) {
		LocalNetworkAddresses.IsLocalNetworkAddress(IPAddress.Parse(address), null).ShouldBe(expected);
	}

	/// <summary>
	/// IPv6 のグローバルアドレスは、接続を受けた PC のアドレスと同じネットワークのものだけを許可することを検証します（#397）。
	/// </summary>
	/// <param name="address">接続元のアドレス</param>
	/// <param name="receivedAddress">接続を受けたこの PC のアドレス</param>
	/// <param name="expected">許可される場合は true</param>
	[Theory]
	[InlineData("2001:db8:1:2:aaaa::1", "2001:db8:1:2:bbbb::1", true)]
	[InlineData("2001:db8:1:3::1", "2001:db8:1:2::1", false)]
	[InlineData("2001:4860:4860::8888", "2001:db8:1:2::1", false)]
	[InlineData("2001:db8:1:2::1", "192.168.1.10", false)]
	[InlineData("2001:db8:1:2::1", "::ffff:192.168.1.10", false)]
	[InlineData("8.8.8.8", "8.8.8.4", false)]
	[InlineData("::ffff:8.8.8.8", "::ffff:192.168.1.10", false)]
	[InlineData("2001:0:4136:e378:8000:63bf:3fff:fdd2", "2001:0:4136:e378:8000:63bf:3fff:fdd3", false)]
	public void IsLocalNetworkAddress_AllowsSameIPv6Subnet(string address, string receivedAddress, bool expected) {
		LocalNetworkAddresses.IsLocalNetworkAddress(IPAddress.Parse(address), IPAddress.Parse(receivedAddress)).ShouldBe(expected);
	}

	/// <summary>
	/// 接続元が不明な場合は許可しないことを検証します。
	/// </summary>
	[Fact]
	public void IsLocalNetworkAddress_Null_ReturnsFalse() {
		LocalNetworkAddresses.IsLocalNetworkAddress(null, IPAddress.Parse("2001:db8:1:2::1")).ShouldBeFalse();
	}

	/// <summary>
	/// ゲートウェイを持つアダプターのアドレスを先にし、重複を除くことを検証します。
	/// </summary>
	[Fact]
	public void OrderCandidates_PrefersAdaptersWithGateway() {
		var result = LocalNetworkAddresses.OrderCandidates([
			(IPAddress.Parse("192.168.56.1"), false, 0),
			(IPAddress.Parse("192.168.1.20"), true, 1),
			(IPAddress.Parse("192.168.1.20"), true, 2),
			(IPAddress.Parse("10.0.0.5"), true, 3),
		]);

		result.Select(x => x.ToString()).ShouldBe(["192.168.1.20", "10.0.0.5", "192.168.56.1"]);
	}

	/// <summary>
	/// 署名だけで受け付けるパス（ファイルと HLS のプレイリスト・セグメント）からメディアアイテム ID を取り出せることを検証します。
	/// </summary>
	/// <param name="path">パス</param>
	/// <param name="expectedId">取り出せる ID。該当しない場合は null</param>
	[Theory]
	[InlineData("/api/items/123/file", 123L)]
	[InlineData("/api/items/7/hls/index.m3u8", 7L)]
	[InlineData("/api/items/7/hls/0.ts", 7L)]
	[InlineData("/api/items/7/hls/12.ts", 7L)]
	[InlineData("/api/items/7/hls/-1.ts", null)]
	[InlineData("/api/items/7/hls/a.ts", null)]
	[InlineData("/api/items/7/hls/ffmpeg.m3u8", null)]
	[InlineData("/api/items/7/hls", null)]
	[InlineData("/api/items/7/hls/1/0.ts", null)]
	[InlineData("/api/items/0/file", 0L)]
	[InlineData("/api/items/123/image", null)]
	[InlineData("/api/items/-1/file", null)]
	[InlineData("/api/items/abc/file", null)]
	[InlineData("/api/items/1/2/file", null)]
	[InlineData("/api/itemsx/1/file", null)]
	[InlineData("/", null)]
	public void TryParseSignedItemPath_ParsesOnlySignedPaths(string path, long? expectedId) {
		var parsed = WebViewerRoutes.TryParseSignedItemPath(new PathString(path), out var id);

		parsed.ShouldBe(expectedId.HasValue);
		if (expectedId is { } expected) {
			id.ShouldBe(expected);
		}
	}

	/// <summary>
	/// 認証なしで受け付けるのは、画面の表示とログインに必要なパスだけであることを検証します。
	/// </summary>
	/// <param name="path">パス</param>
	/// <param name="expected">認証なしで受け付ける場合は true</param>
	[Theory]
	[InlineData("/", true)]
	[InlineData("/app.js", true)]
	[InlineData("/app.css", true)]
	[InlineData("/api/strings", true)]
	[InlineData("/api/login", true)]
	[InlineData("/api/session", false)]
	[InlineData("/api/items", false)]
	[InlineData("/api/items/1/thumbnail", false)]
	[InlineData("/API/LOGIN", false)]
	public void IsPublicPath_AllowsOnlyLoginAndPageAssets(string path, bool expected) {
		WebViewerRoutes.IsPublicPath(new PathString(path)).ShouldBe(expected);
	}

	/// <summary>
	/// 署名付きのファイルのパスは、署名を URL エンコードして含めることを検証します。
	/// </summary>
	[Fact]
	public void CreateSignedFilePath_IncludesEscapedSignature() {
		WebViewerRoutes.CreateSignedFilePath(5, "a+b/c").ShouldBe("/api/items/5/file?sig=a%2Bb%2Fc");
		WebViewerRoutes.CreateSignedHlsPlaylistPath(5, "a+b/c").ShouldBe("/api/items/5/hls/index.m3u8?sig=a%2Bb%2Fc");
		WebViewerRoutes.CreateSignedHlsSegmentUri(3, "a+b/c").ShouldBe("3.ts?sig=a%2Bb%2Fc");
	}

	/// <summary>
	/// 画像は常に画像として、動画はブラウザで再生できる形式は動画として、それ以外の動画は変換しながら再生し、アーカイブと PDF はページをめくって、それ以外はファイルとして開くことを検証します。
	/// </summary>
	/// <param name="mediaType">メディアの種別</param>
	/// <param name="path">ファイルのパス</param>
	/// <param name="expected">開き方（<see cref="WebViewerOpenMode"/> の名前。内部の型は公開メソッドの引数にできないため名前で渡す）</param>
	[Theory]
	[InlineData(MediaType.Image, "a.jpg", nameof(WebViewerOpenMode.Image))]
	[InlineData(MediaType.Image, "a.HEIC", nameof(WebViewerOpenMode.Image))]
	[InlineData(MediaType.Video, "a.MP4", nameof(WebViewerOpenMode.Video))]
	[InlineData(MediaType.Video, "a.webm", nameof(WebViewerOpenMode.Video))]
	[InlineData(MediaType.Video, "a.mkv", nameof(WebViewerOpenMode.Stream))]
	[InlineData(MediaType.Video, "a.wmv", nameof(WebViewerOpenMode.Stream))]
	[InlineData(MediaType.Video, "a.avi", nameof(WebViewerOpenMode.Stream))]
	[InlineData(MediaType.Pdf, "a.pdf", nameof(WebViewerOpenMode.Pages))]
	[InlineData(MediaType.Archive, "a.zip", nameof(WebViewerOpenMode.Pages))]
	public void GetOpenMode_ReturnsExpectedMode(MediaType mediaType, string path, string expected) {
		MediaContentTypes.GetOpenMode(mediaType, path).ShouldBe(Enum.Parse<WebViewerOpenMode>(expected));
	}

	/// <summary>
	/// ブラウザで表示できない画像形式は変換対象になることを検証します。
	/// </summary>
	/// <param name="path">ファイルのパス</param>
	/// <param name="expected">そのまま表示できる場合は true</param>
	[Theory]
	[InlineData("a.JPG", true)]
	[InlineData("a.png", true)]
	[InlineData("a.webp", true)]
	[InlineData("a.heic", false)]
	[InlineData("a.cr2", false)]
	[InlineData("a.psd", false)]
	[InlineData("a.tiff", false)]
	public void IsBrowserDisplayableImage_ReturnsExpected(string path, bool expected) {
		MediaContentTypes.IsBrowserDisplayableImage(path).ShouldBe(expected);
	}

	/// <summary>
	/// 再生に必要な Content-Type が返り、判定できない場合は汎用の値になることを検証します。
	/// </summary>
	/// <param name="path">ファイルのパス</param>
	/// <param name="expected">Content-Type</param>
	[Theory]
	[InlineData("a.mp4", "video/mp4")]
	[InlineData("a.m4v", "video/mp4")]
	[InlineData("a.webm", "video/webm")]
	[InlineData("a.jpg", "image/jpeg")]
	[InlineData("a.avif", "image/avif")]
	[InlineData("a.unknownext", MediaContentTypes.FallbackContentType)]
	public void GetContentType_ReturnsExpected(string path, string expected) {
		MediaContentTypes.GetContentType(path).ShouldBe(expected);
	}

	/// <summary>
	/// ブラウザでそのまま開いてよい Content-Type は画像（SVG を除く）・動画・音声・PDF だけであることを検証します。
	/// </summary>
	/// <param name="contentType">Content-Type</param>
	/// <param name="expected">そのまま開いてよいかどうか</param>
	[Theory]
	[InlineData("image/jpeg", true)]
	[InlineData("video/mp4", true)]
	[InlineData("audio/mpeg", true)]
	[InlineData("application/pdf", true)]
	[InlineData("Image/PNG", true)]
	[InlineData("image/svg+xml", false)]
	[InlineData("text/html", false)]
	[InlineData("text/html; charset=utf-8", false)]
	[InlineData("application/xhtml+xml", false)]
	[InlineData("text/javascript", false)]
	[InlineData(MediaContentTypes.FallbackContentType, false)]
	public void IsSafeInlineContentType_ReturnsExpected(string contentType, bool expected) {
		MediaContentTypes.IsSafeInlineContentType(contentType).ShouldBe(expected);
	}

	/// <summary>
	/// ポートの使用中・予約による失敗を、内側の例外も含めて判定できることを検証します。
	/// </summary>
	[Fact]
	public void IsPortUnavailable_DetectsAddressInUse() {
		WebViewerService.IsPortUnavailable(new AddressInUseException("in use")).ShouldBeTrue();
		WebViewerService.IsPortUnavailable(new IOException("wrap", new System.Net.Sockets.SocketException((int)System.Net.Sockets.SocketError.AccessDenied))).ShouldBeTrue();
		WebViewerService.IsPortUnavailable(new InvalidOperationException("other")).ShouldBeFalse();
	}
}