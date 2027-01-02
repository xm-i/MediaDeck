using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces;
using MediaDeck.Composition.Interfaces.MediaItemTypes;
using MediaDeck.Composition.Interfaces.MediaItemTypes.Models;
using MediaDeck.Composition.Objects;
using MediaDeck.Composition.Tables;
using MediaDeck.Core.Models.NotificationDispatcher;
using MediaDeck.Core.Services;
using MediaDeck.Core.Services.ThumbnailRegeneration;
using MediaDeck.Core.Tests.Models.Files.Sort;
using Moq;
using R3;

namespace MediaDeck.Core.Tests.Services.ThumbnailRegeneration;

/// <summary>
/// 実物の <see cref="ThumbnailRegenerationService"/> と、作り直す処理だけを差し替えた依存オブジェクトの組です。
/// </summary>
internal sealed class ThumbnailRegenerationTestHost : IDisposable {
	/// <summary>
	/// 待機の上限時間。
	/// </summary>
	public static readonly TimeSpan WaitLimit = TestTimeouts.Wait;

	/// <summary>
	/// 次に割り当てる ID。<see cref="FileNotifications"/> は全テストで共有されるため、ほかのテストの ID と重ならない値から始める。
	/// </summary>
	private static long _nextId = 7_000_000;

	private readonly SqliteTestDbFactory _dbFactory = new();
	private readonly AppNotificationDispatcher _notificationDispatcher = new();
	private readonly List<Call> _calls = [];
	private readonly List<AppNotification> _notifications = [];

	/// <summary>
	/// <see cref="ThumbnailRegenerationTestHost"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="cloudOnlyFiles">クラウドにしかないファイルの扱いを決めるクラス（省略可）。</param>
	public ThumbnailRegenerationTestHost(CloudOnlyFilePolicy? cloudOnlyFiles = null) {
		var typeService = new Mock<IMediaItemTypeService>();
		typeService.Setup(x => x.IncludeTables(It.IsAny<IQueryable<MediaItem>>())).Returns<IQueryable<MediaItem>>(x => x);
		typeService.Setup(x => x.CreateMediaItemModelFromRecord(It.IsAny<MediaItem>())).Returns<MediaItem>(record => new TestFileModel {
			Id = record.MediaItemId,
			MediaType = record.MediaType,
			FilePath = record.FilePath,
			ThumbnailFilePath = record.ThumbnailFileName,
			ThumbnailSize = record.ThumbnailSize,
			HealthStatus = record.HealthStatus,
		});
		var stringProvider = new Mock<IStringProvider>();
		stringProvider.Setup(x => x.GetString(It.IsAny<string>())).Returns<string>(key => key);
		stringProvider.Setup(x => x.GetString(It.IsAny<string>(), It.IsAny<object?[]>()))
			.Returns((string key, object?[] args) => $"{key}({string.Join(",", args)})");
		this._notificationDispatcher.Notify.Subscribe(x => {
			lock (this._notifications) {
				this._notifications.Add(x);
			}
		});
		this.Service = new ThumbnailRegenerationService(
			this._dbFactory,
			typeService.Object,
			Enum.GetValues<MediaType>().Where(x => x != MediaType.Unknown).Select(x => new Regenerator(this, x)),
			this._notificationDispatcher,
			stringProvider.Object,
			cloudOnlyFiles: cloudOnlyFiles);
	}

	/// <summary>
	/// テスト対象のサービス。
	/// </summary>
	public ThumbnailRegenerationService Service {
		get;
	}

	/// <summary>
	/// 作り直す処理の代わりに呼ぶ関数。作り直した場合は true を返す。既定では何もせず true を返す。
	/// </summary>
	public Func<IMediaItemModel, CancellationToken, Task<bool>> OnRegenerate {
		get;
		set;
	} = (_, _) => Task.FromResult(true);

	/// <summary>
	/// 作り直す処理が呼ばれた対象（呼ばれた順）。
	/// </summary>
	public IReadOnlyList<Call> Calls {
		get {
			lock (this._calls) {
				return [.. this._calls];
			}
		}
	}

	/// <summary>
	/// 発行されたアプリ内通知（発行順）。
	/// </summary>
	public IReadOnlyList<AppNotification> Notifications {
		get {
			lock (this._notifications) {
				return [.. this._notifications];
			}
		}
	}

	/// <summary>
	/// メディアアイテムを DB に登録します。
	/// </summary>
	/// <param name="filePath">ファイルパス。</param>
	/// <param name="mediaType">メディアタイプ。</param>
	/// <param name="healthStatus">読み込みの状態。</param>
	/// <returns>登録したメディアアイテムの ID。</returns>
	public long AddMediaItem(string filePath, MediaType mediaType, FileHealthStatus healthStatus = FileHealthStatus.Normal) {
		var id = Interlocked.Increment(ref _nextId);
		using var db = this._dbFactory.CreateDbContext();
		db.MediaItems.Add(TestMediaItems.Create(id, filePath, mediaType, x => x.HealthStatus = healthStatus));
		db.SaveChanges();
		return id;
	}

	/// <summary>
	/// 記録した呼び出しを消します。
	/// </summary>
	public void ClearCalls() {
		lock (this._calls) {
			this._calls.Clear();
		}
	}

	/// <summary>
	/// 次にアプリ内通知が発行されるまで待つタスクを作ります。取りこぼしのないよう、処理を始める前に呼び出してください。
	/// </summary>
	/// <returns>次の通知。</returns>
	public Task<AppNotification> NextNotificationAsync() {
		return this._notificationDispatcher.Notify.FirstAsync().WaitAsync(WaitLimit);
	}

	/// <inheritdoc />
	public void Dispose() {
		this.Service.Dispose();
		this._dbFactory.Dispose();
	}

	/// <summary>
	/// 作り直す処理の呼び出しの記録です。
	/// </summary>
	/// <param name="FilePath">対象のファイルパス。</param>
	/// <param name="Settings">渡された設定値。</param>
	public sealed record Call(string FilePath, ThumbnailRegenerationSettings? Settings);

	/// <summary>
	/// 呼び出しを記録し、<see cref="OnRegenerate"/> に任せる作り直し処理です。
	/// </summary>
	/// <param name="host">記録先。</param>
	/// <param name="mediaType">対象とするメディアタイプ。</param>
	private sealed class Regenerator(ThumbnailRegenerationTestHost host, MediaType mediaType) : IThumbnailRegenerator {
		/// <inheritdoc />
		public MediaType MediaType {
			get;
		} = mediaType;

		/// <inheritdoc />
		public Task<bool> RegenerateAsync(IMediaItemModel target, ThumbnailRegenerationSettings? settings, CancellationToken cancellationToken) {
			lock (host._calls) {
				host._calls.Add(new Call(target.FilePath, settings));
			}
			return host.OnRegenerate(target, cancellationToken);
		}
	}
}