using MediaDeck.Composition.Database;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces.MediaItemTypes.Models;
using MediaDeck.Composition.Interfaces.Services;
using MediaDeck.Composition.Tables;
using MediaDeck.Core.Models.Files;
using MediaDeck.Core.Services.Database;
using Microsoft.EntityFrameworkCore;
using Moq;
using Shouldly;

namespace MediaDeck.Core.Tests.Models.Files;

/// <summary>
/// <see cref="MediaItemRateEditor"/> の単体テスト。
/// </summary>
[Collection(FileNotificationsCollection.Name)]
public sealed class MediaItemRateEditorTests : IDisposable {
	private readonly SqliteTestDbFactory _dbFactory = new();

	/// <summary>
	/// テストで使ったリソースを破棄します。
	/// </summary>
	public void Dispose() {
		this._dbFactory.Dispose();
	}

	/// <summary>
	/// 1 回の更新文に収まらない件数でも、対象のファイルだけがすべて更新され、書き込みは 1 回にまとまることを検証します。
	/// </summary>
	/// <param name="count">対象の件数</param>
	[Theory]
	[InlineData(1)]
	[InlineData(500)]
	[InlineData(1201)]
	public async Task SetRateAsync_UpdatesOnlyTargetsInSingleWrite(int count) {
		await this.AddItemsAsync(count + 1);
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

		await new MediaItemRateEditor(this._dbFactory, countingCoordinator.Object).SetRateAsync(files, 4);

		writes.ShouldBe(1);
		files.ShouldAllBe(x => x.Rate == 4);
		await using var db = await this._dbFactory.CreateDbContextAsync();
		(await db.MediaItems.CountAsync(x => x.Rate == 4)).ShouldBe(count);
		(await db.MediaItems.SingleAsync(x => x.MediaItemId == count + 1)).Rate.ShouldBe(1);
	}

	/// <summary>
	/// すべてのファイルの値を書き換えてから通知し、途中の値が見えないことを検証します。
	/// </summary>
	[Fact]
	public async Task SetRateAsync_NotifiesAfterAllFilesAreUpdated() {
		await this.AddItemsAsync(2);
		var first = CreateFile(1);
		var second = CreateFile(2);
		var observed = new List<(int, int)>();
		first.Setup(x => x.NotifyChanged()).Callback(() => observed.Add((first.Object.Rate, second.Object.Rate)));
		second.Setup(x => x.NotifyChanged()).Callback(() => observed.Add((first.Object.Rate, second.Object.Rate)));

		await new MediaItemRateEditor(this._dbFactory, new DatabaseWriteCoordinator()).SetRateAsync([first.Object, second.Object], 5);

		observed.ShouldBe([(5, 5), (5, 5)]);
	}

	/// <summary>
	/// 元に戻せるよう、変更前の評価をファイルごとに返すことを検証します。続けて変更した場合は、直前の変更後の値を返します。
	/// </summary>
	[Fact]
	public async Task SetRateAsync_ReturnsPreviousRates() {
		await this.AddItemsAsync(2);
		var first = CreateFile(1).Object;
		var second = CreateFile(2).Object;
		second.Rate = MediaItemRateSummary.Unrated;
		var editor = new MediaItemRateEditor(this._dbFactory, new DatabaseWriteCoordinator());

		(await editor.SetRateAsync([first, second], 5)).ShouldBe([new(first, 1), new(second, MediaItemRateSummary.Unrated)]);
		(await editor.SetRateAsync([first], 3)).ShouldBe([new(first, 5)]);
		(await editor.SetRateAsync([], 3)).ShouldBeEmpty();
	}

	/// <summary>
	/// 保存に失敗した場合は、画面側の値を変えず、通知もしないことを検証します。
	/// </summary>
	[Fact]
	public async Task SetRateAsync_SaveFails_KeepsFilesUnchanged() {
		var file = CreateFile(1);
		var factory = new Mock<IDbContextFactory<MediaDeckDbContext>>();
		factory.Setup(x => x.CreateDbContextAsync(It.IsAny<CancellationToken>())).ThrowsAsync(new IOException("disk full"));
		var editor = new MediaItemRateEditor(factory.Object, new DatabaseWriteCoordinator());

		await Should.ThrowAsync<IOException>(() => editor.SetRateAsync([file.Object], 5));

		file.Object.Rate.ShouldBe(1);
		file.Verify(x => x.NotifyChanged(), Times.Never);
	}

	/// <summary>
	/// 対象がない場合は、DB に書き込まないことを検証します。
	/// </summary>
	[Fact]
	public async Task SetRateAsync_NoFiles_DoesNotWrite() {
		var coordinator = new Mock<IDatabaseWriteCoordinator>(MockBehavior.Strict);

		await new MediaItemRateEditor(this._dbFactory, coordinator.Object).SetRateAsync([], 5);

		coordinator.VerifyNoOtherCalls();
	}

	/// <summary>
	/// 評価 1 のファイルのモックを作成します。
	/// </summary>
	/// <param name="id">メディアアイテムの ID</param>
	/// <returns>ファイルのモック</returns>
	private static Mock<IMediaItemModel> CreateFile(long id) {
		var file = new Mock<IMediaItemModel>();
		file.SetupGet(x => x.Id).Returns(id);
		file.SetupProperty(x => x.Rate, 1);
		return file;
	}

	/// <summary>
	/// 評価 1 のメディアアイテムを、ID 1 から順に DB へ追加します。
	/// </summary>
	/// <param name="count">追加する件数</param>
	private async Task AddItemsAsync(int count) {
		await using var db = await this._dbFactory.CreateDbContextAsync();
		db.MediaItems.AddRange(Enumerable.Range(1, count).Select(id => new MediaItem {
			MediaItemId = id,
			MediaType = MediaType.Image,
			DirectoryPath = "/photos",
			FilePath = $"/photos/{id}.jpg",
			Description = string.Empty,
			IsUnderFolderGroup = false,
			Rate = 1
		}));
		await db.SaveChangesAsync();
	}
}