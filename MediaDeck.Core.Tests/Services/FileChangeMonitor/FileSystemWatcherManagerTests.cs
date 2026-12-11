using MediaDeck.Core.Services.FileChangeMonitor;
using Microsoft.Extensions.Logging.Abstractions;
using Shouldly;

namespace MediaDeck.Core.Tests.Services.FileChangeMonitor;

/// <summary>
/// <see cref="FileSystemWatcherManager"/> の単体テスト。監視の停止からの復旧を検証します。
/// </summary>
public sealed class FileSystemWatcherManagerTests : IDisposable {
	private readonly string _rootDir;
	private readonly List<Exception> _errors = [];
	private readonly FileSystemWatcherManager _sut;

	/// <summary>
	/// テスト用の一時ディレクトリと監視マネージャーを初期化します。
	/// </summary>
	public FileSystemWatcherManagerTests() {
		this._rootDir = Path.Combine(Path.GetTempPath(), $"MD_WatcherTests_{Guid.NewGuid():N}");
		Directory.CreateDirectory(this._rootDir);
		this._sut = new FileSystemWatcherManager(
			NullLogger.Instance,
			_ => { },
			(_, _) => { },
			_ => { },
			_ => { },
			this._errors.Add);
	}

	/// <summary>
	/// 監視マネージャーと一時ディレクトリを破棄します。
	/// </summary>
	public void Dispose() {
		this._sut.Dispose();
		if (Directory.Exists(this._rootDir)) {
			Directory.Delete(this._rootDir, recursive: true);
		}
	}

	/// <summary>
	/// 起動時に存在しないフォルダー（ドライブ未接続など）は再試行待ちになり、フォルダーが現れたら監視を開始することを検証します。
	/// </summary>
	[Fact]
	public void AddWatcher_WhenFolderMissing_StartsWatchingAfterFolderAppears() {
		var path = Path.Combine(this._rootDir, "later");

		this._sut.AddWatcher(path);
		this._sut.IsWatching(path).ShouldBeFalse();
		this._sut.IsPending(path).ShouldBeTrue();

		this._sut.RetryPendingWatchers();
		this._sut.IsPending(path).ShouldBeTrue();

		Directory.CreateDirectory(path);
		this._sut.RetryPendingWatchers();

		this._sut.IsWatching(path).ShouldBeTrue();
		this._sut.IsPending(path).ShouldBeFalse();
	}

	/// <summary>
	/// 監視が停止するエラーの後は再試行待ちになり、再試行で監視を再開することを検証します。
	/// </summary>
	[Fact]
	public void HandleWatcherFailure_WhenWatcherStops_RestartsOnRetry() {
		this._sut.AddWatcher(this._rootDir);
		this._sut.IsWatching(this._rootDir).ShouldBeTrue();

		var error = new IOException("network name is no longer available");
		this._sut.HandleWatcherFailure(this._rootDir, error);

		this._sut.IsWatching(this._rootDir).ShouldBeFalse();
		this._sut.IsPending(this._rootDir).ShouldBeTrue();
		this._errors.ShouldHaveSingleItem().ShouldBeSameAs(error);

		this._sut.RetryPendingWatchers();
		this._sut.IsWatching(this._rootDir).ShouldBeTrue();
	}

	/// <summary>
	/// バッファオーバーフローでは監視は止まらないため、監視を続けることを検証します。
	/// </summary>
	[Fact]
	public void HandleWatcherFailure_WhenBufferOverflow_KeepsWatching() {
		this._sut.AddWatcher(this._rootDir);

		this._sut.HandleWatcherFailure(this._rootDir, new InternalBufferOverflowException());

		this._sut.IsWatching(this._rootDir).ShouldBeTrue();
		this._sut.IsPending(this._rootDir).ShouldBeFalse();
		this._errors.Count.ShouldBe(1);
	}

	/// <summary>
	/// 監視を外したフォルダーは再試行の対象からも外れることを検証します。
	/// </summary>
	[Fact]
	public void RemoveWatcher_RemovesPendingFolder() {
		var path = Path.Combine(this._rootDir, "removed");
		this._sut.AddWatcher(path);

		this._sut.RemoveWatcher(path);
		Directory.CreateDirectory(path);
		this._sut.RetryPendingWatchers();

		this._sut.IsPending(path).ShouldBeFalse();
		this._sut.IsWatching(path).ShouldBeFalse();
	}
}