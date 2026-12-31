using MediaDeck.Composition.Interfaces.Threading;
using MediaDeck.Core.Services;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Shouldly;

namespace MediaDeck.Core.Tests.Services;

/// <summary>
/// <see cref="OpenFileReleaseService"/> の単体テスト。
/// </summary>
public sealed class OpenFileReleaseServiceTests {
	private readonly Mock<IUiDispatcher> _uiDispatcher = new();
	private readonly OpenFileReleaseService _service;

	/// <summary>
	/// <see cref="OpenFileReleaseServiceTests"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	public OpenFileReleaseServiceTests() {
		this._uiDispatcher
			.Setup(x => x.RunAsync(It.IsAny<Action>()))
			.Returns<Action>(x => {
				x();
				return Task.CompletedTask;
			});
		this._service = new OpenFileReleaseService(this._uiDispatcher.Object, NullLogger<OpenFileReleaseService>.Instance);
	}

	/// <summary>
	/// 登録中の処理だけを UI スレッドで呼び出し、大文字と小文字を区別せずに比べられるパスを渡すことを検証します。
	/// </summary>
	[Fact]
	public async Task ReleaseAsync_InvokesOnlyRegisteredHandlers() {
		var calls = new List<string>();
		var first = this._service.Register(paths => calls.Add($"first:{paths.Contains(@"C:\VIDEO.MP4")}"));
		using var second = this._service.Register(paths => calls.Add($"second:{paths.Contains(@"C:\other.mp4")}"));

		await this._service.ReleaseAsync([@"C:\video.mp4"]);
		first.Dispose();
		first.Dispose();
		await this._service.ReleaseAsync([@"C:\video.mp4"]);

		calls.ShouldBe(["first:True", "second:False", "second:False"]);
		this._uiDispatcher.Verify(x => x.RunAsync(It.IsAny<Action>()), Times.Exactly(2));
	}

	/// <summary>
	/// 閉じさせる相手やパスがないときは、UI スレッドを使わないことを検証します。
	/// </summary>
	[Fact]
	public async Task ReleaseAsync_DoesNothing_WithoutHandlersOrPaths() {
		await this._service.ReleaseAsync([@"C:\video.mp4"]);
		using var registration = this._service.Register(_ => throw new InvalidOperationException());
		await this._service.ReleaseAsync([]);

		this._uiDispatcher.Verify(x => x.RunAsync(It.IsAny<Action>()), Times.Never);
	}

	/// <summary>
	/// 1 つの処理が例外を出しても残りの処理を続け、呼び出し元には例外を伝えないことを検証します。
	/// </summary>
	[Fact]
	public async Task ReleaseAsync_ContinuesAfterException() {
		var isCalled = false;
		using var broken = this._service.Register(_ => throw new InvalidOperationException());
		using var next = this._service.Register(_ => isCalled = true);

		await this._service.ReleaseAsync([@"C:\video.mp4"]);

		isCalled.ShouldBeTrue();
	}

	/// <summary>
	/// アプリの終了中で UI スレッドが処理を受け付けないときも、呼び出し元には例外を伝えないことを検証します。
	/// </summary>
	[Fact]
	public async Task ReleaseAsync_DoesNotThrow_WhenUiThreadIsUnavailable() {
		this._uiDispatcher.Setup(x => x.RunAsync(It.IsAny<Action>())).ThrowsAsync(new InvalidOperationException());
		using var registration = this._service.Register(_ => { });

		await Should.NotThrowAsync(() => this._service.ReleaseAsync([@"C:\video.mp4"]));
	}
}