using MediaDeck.Composition.Database;
using MediaDeck.Composition.Interfaces.MediaItemTypes.Models;
using MediaDeck.Composition.Interfaces.Services;
using MediaDeck.Core.Models.Files;
using MediaDeck.Core.Models.NotificationDispatcher;
using MediaDeck.Core.Services.Database;
using Microsoft.EntityFrameworkCore;
using Moq;
using R3;
using Shouldly;

namespace MediaDeck.Core.Tests.Models.Files;

/// <summary>
/// <see cref="MediaItemFavoriteEditor"/> と <see cref="MediaItemFavoriteSummary"/> の単体テスト。
/// </summary>
[Collection(FileNotificationsCollection.Name)]
public sealed class MediaItemFavoriteEditorTests : IDisposable {
	private readonly SqliteTestDbFactory _dbFactory = new();

	/// <summary>
	/// テストで使ったリソースを破棄します。
	/// </summary>
	public void Dispose() {
		this._dbFactory.Dispose();
	}

	/// <summary>
	/// 1 回の更新文に収まらない件数でも、対象のファイルだけが更新され、書き込みと一覧全体への通知は 1 回にまとまり、評価は変わらないことを検証します。
	/// </summary>
	/// <param name="count">対象の件数</param>
	[Theory]
	[InlineData(1)]
	[InlineData(1201)]
	public async Task SetFavoriteAsync_UpdatesOnlyTargetsInSingleWrite(int count) {
		await TestMediaItems.SeedAsync(this._dbFactory, [.. Enumerable.Range(1, count + 1).Select(id => TestMediaItems.Create(id, configure: x => x.Rate = 3))]);
		var files = Enumerable.Range(1, count).Select(id => CreateFile(id).Object).ToArray();
		using var coordinator = new DatabaseWriteCoordinator();
		var writes = 0;
		var countingCoordinator = new Mock<IDatabaseWriteCoordinator>();
		countingCoordinator
			.Setup(x => x.ExecuteAsync(It.IsAny<Func<CancellationToken, Task>>(), It.IsAny<CancellationToken>()))
			.Returns<Func<CancellationToken, Task>, CancellationToken>((operation, ct) => {
				writes++;
				return coordinator.ExecuteAsync(operation, ct);
			});
		var notifications = new List<IReadOnlyCollection<IMediaItemModel>>();
		using var subscription = FileNotifications.FavoritesUpdated.Subscribe(notifications.Add);
		var editor = new MediaItemFavoriteEditor(this._dbFactory, countingCoordinator.Object);

		await editor.SetFavoriteAsync(files, true);

		writes.ShouldBe(1);
		notifications.ShouldHaveSingleItem().ShouldBe(files);
		files.ShouldAllBe(x => x.IsFavorite);
		await using var db = await this._dbFactory.CreateDbContextAsync();
		(await db.MediaItems.CountAsync(x => x.IsFavorite)).ShouldBe(count);
		(await db.MediaItems.SingleAsync(x => x.MediaItemId == count + 1)).IsFavorite.ShouldBeFalse();
		(await db.MediaItems.CountAsync(x => x.Rate == 3)).ShouldBe(count + 1);

		await editor.SetFavoriteAsync([files[0]], false);

		files[0].IsFavorite.ShouldBeFalse();
		(await db.MediaItems.CountAsync(x => x.IsFavorite)).ShouldBe(count - 1);
	}

	/// <summary>
	/// すべてのファイルの値を書き換えてから通知し、途中の値が見えないことを検証します。
	/// </summary>
	[Fact]
	public async Task SetFavoriteAsync_NotifiesAfterAllFilesAreUpdated() {
		var first = CreateFile(1);
		var second = CreateFile(2);
		var observed = new List<(bool, bool)>();
		first.Setup(x => x.NotifyChanged()).Callback(() => observed.Add((first.Object.IsFavorite, second.Object.IsFavorite)));
		second.Setup(x => x.NotifyChanged()).Callback(() => observed.Add((first.Object.IsFavorite, second.Object.IsFavorite)));

		await new MediaItemFavoriteEditor(this._dbFactory, new DatabaseWriteCoordinator()).SetFavoriteAsync([first.Object, second.Object], true);

		observed.ShouldBe([(true, true), (true, true)]);
	}

	/// <summary>
	/// 保存に失敗した場合は、画面側の値を変えず、通知もしないことを検証します。
	/// </summary>
	[Fact]
	public async Task SetFavoriteAsync_SaveFails_KeepsFilesUnchanged() {
		var file = CreateFile(1);
		var factory = new Mock<IDbContextFactory<MediaDeckDbContext>>();
		factory.Setup(x => x.CreateDbContextAsync(It.IsAny<CancellationToken>())).ThrowsAsync(new IOException("disk full"));
		var editor = new MediaItemFavoriteEditor(factory.Object, new DatabaseWriteCoordinator());

		await Should.ThrowAsync<IOException>(() => editor.SetFavoriteAsync([file.Object], true));

		file.Object.IsFavorite.ShouldBeFalse();
		file.Verify(x => x.NotifyChanged(), Times.Never);
	}

	/// <summary>
	/// 対象がない場合は、DB に書き込まないことを検証します。
	/// </summary>
	[Fact]
	public async Task SetFavoriteAsync_NoFiles_DoesNotWrite() {
		var coordinator = new Mock<IDatabaseWriteCoordinator>(MockBehavior.Strict);

		await new MediaItemFavoriteEditor(this._dbFactory, coordinator.Object).SetFavoriteAsync([], true);

		coordinator.VerifyNoOtherCalls();
	}

	/// <summary>
	/// 集計で、すべてお気に入り・一部だけお気に入り・ファイルなしを区別することを検証します。
	/// </summary>
	/// <param name="favorites">ファイルごとの、お気に入りかどうか</param>
	/// <param name="favoriteCount">お気に入りの件数</param>
	/// <param name="isAll">すべてお気に入りかどうか</param>
	/// <param name="isMixed">一部だけがお気に入りかどうか</param>
	[Theory]
	[InlineData(new bool[0], 0, false, false)]
	[InlineData(new[] { false, false }, 0, false, false)]
	[InlineData(new[] { true, false, false }, 1, false, true)]
	[InlineData(new[] { true, true }, 2, true, false)]
	public void Summary_DistinguishesAllMixedAndNone(bool[] favorites, int favoriteCount, bool isAll, bool isMixed) {
		var summary = MediaItemFavoriteSummary.Create([.. favorites.Select((x, i) => CreateFile(i, x).Object)]);

		summary.ShouldBe(new MediaItemFavoriteSummary(favoriteCount, favorites.Length));
		(summary.IsAll, summary.IsMixed).ShouldBe((isAll, isMixed));
	}

	/// <summary>
	/// ファイルのモックを作成します。
	/// </summary>
	/// <param name="id">メディアアイテムの ID</param>
	/// <param name="isFavorite">お気に入りかどうか</param>
	/// <returns>ファイルのモック</returns>
	private static Mock<IMediaItemModel> CreateFile(long id, bool isFavorite = false) {
		var file = new Mock<IMediaItemModel>();
		file.SetupGet(x => x.Id).Returns(id);
		file.SetupProperty(x => x.IsFavorite, isFavorite);
		return file;
	}
}