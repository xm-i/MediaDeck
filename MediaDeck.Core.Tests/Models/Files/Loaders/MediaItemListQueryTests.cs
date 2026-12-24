using System.Reflection;
using System.Text.RegularExpressions;
using MediaDeck.Common.Objects;
using MediaDeck.Composition.Database;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces;
using MediaDeck.Composition.Interfaces.MediaItemTypes;
using MediaDeck.Composition.Interfaces.MediaItemTypes.Models;
using MediaDeck.Composition.Interfaces.Primitives;
using MediaDeck.Composition.Interfaces.Tags;
using MediaDeck.Composition.Tables;
using MediaDeck.Composition.Tables.Metadata;
using MediaDeck.Core.Models.Files.Loaders;
using MediaDeck.MediaItemTypes.Pdf.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using Shouldly;

namespace MediaDeck.Core.Tests.Models.Files.Loaders;

/// <summary>
/// <see cref="MediaItemListQuery"/> の単体テスト。
/// </summary>
public sealed partial class MediaItemListQueryTests : IDisposable {
	private readonly SqliteTestDbFactory _dbFactory = new();
	private readonly ServiceProvider _provider;

	/// <summary>
	/// アプリと同じ登録内容で、UI に依存するサービスだけをモックにした DI コンテナを構築します。
	/// </summary>
	public MediaItemListQueryTests() {
		var locationFactory = new Mock<ILocationFactory>();
		locationFactory
			.Setup(x => x.Create(It.IsAny<double>(), It.IsAny<double>(), It.IsAny<double?>()))
			.Returns<double, double, double?>((lat, lon, alt) => {
				var location = new Mock<ILocation>();
				location.Setup(x => x.Latitude).Returns(lat);
				location.Setup(x => x.Longitude).Returns(lon);
				location.Setup(x => x.Altitude).Returns(alt);
				return location.Object;
			});
		var services = new ServiceCollection();
		services.AddLogging();
		MediaDeck.Composition.DIRegistration.AddGeneratedServices(services);
		MediaDeck.MediaItemTypes.DIRegistration.AddGeneratedServices(services);
		MediaDeck.Core.DIRegistration.AddGeneratedServices(services);
		MediaDeck.Store.DIRegistration.AddGeneratedServices(services);
		services.AddSingleton<IDbContextFactory<MediaDeckDbContext>>(this._dbFactory);
		services.AddSingleton<IStringProvider, StubStringProvider>();
		services.AddSingleton(locationFactory.Object);
		services.AddSingleton(Mock.Of<IPdfDocumentOperator>());
		this._provider = services.BuildServiceProvider();
	}

	/// <summary>
	/// テスト用リソースを解放します。
	/// </summary>
	public void Dispose() {
		this._provider.Dispose();
		this._dbFactory.Dispose();
	}

	/// <summary>
	/// 一覧用に読み込んだファイルのモデルが、すべての列を読み込んだ場合と同じ内容になることを検証します。
	/// 一覧で使う列を増やしたのにクエリへの追加を忘れると失敗します。
	/// </summary>
	/// <param name="mediaType">メディア種別</param>
	[Theory]
	[InlineData(MediaType.Image)]
	[InlineData(MediaType.Video)]
	[InlineData(MediaType.Pdf)]
	[InlineData(MediaType.Archive)]
	[InlineData(MediaType.FolderGroup)]
	[InlineData(MediaType.Unknown)]
	public async Task StreamListItemsAsync_CreatesSameModelAsFullRecord(MediaType mediaType) {
		await this.SeedFullItemAsync(mediaType);
		using var scope = this._provider.CreateScope();
		await scope.ServiceProvider.GetRequiredService<ITagsManager>().InitializeAsync();
		var typeService = scope.ServiceProvider.GetRequiredService<IMediaItemTypeService>();

		await using var db = await this._dbFactory.CreateDbContextAsync();
		var fullRecord = await typeService.IncludeTables(db.MediaItems.AsNoTracking().Include(x => x.MediaItemTags)).SingleAsync();
		var listRecord = (await ReadAsync(db, db.MediaItems.AsNoTracking().OrderBy(x => x.MediaItemId))).ShouldHaveSingleItem();
		using var expected = typeService.CreateMediaItemModelFromRecord(fullRecord);
		using var actual = typeService.CreateMediaItemModelFromRecord(listRecord);

		actual.Tags.Select(x => x.TagId).ShouldBe([1]);
		Describe(actual).ShouldBe(Describe(expected));
	}

	/// <summary>
	/// メタデータは、PDF とアーカイブのページ数だけを読み込むことを検証します。
	/// </summary>
	/// <param name="mediaType">メディア種別</param>
	/// <param name="expectedKeys">読み込むキー</param>
	[Theory]
	[InlineData(MediaType.Image, new string[0])]
	[InlineData(MediaType.Pdf, new[] { "PageCount" })]
	[InlineData(MediaType.Archive, new[] { "PageCount" })]
	public async Task StreamListItemsAsync_ReadsOnlyPageCountFromMetadata(MediaType mediaType, string[] expectedKeys) {
		await this.SeedFullItemAsync(mediaType);

		await using var db = await this._dbFactory.CreateDbContextAsync();
		var item = (await ReadAsync(db, db.MediaItems.AsNoTracking().OrderBy(x => x.MediaItemId))).ShouldHaveSingleItem();

		(item.Metadata?.Entries.Select(x => x.Key) ?? []).ShouldBe(expectedKeys);
	}

	/// <summary>
	/// 件数を制限したクエリでも、メタデータの列を並び替えの対象に含めない（必要な行だけ ID で引き直す）ことを検証します。
	/// 含めると、表示しない行も含めて全件のメタデータを読んでしまいます。
	/// </summary>
	[Fact]
	public async Task StreamListItemsAsync_WithLimit_DoesNotReadMetadataColumnForSorting() {
		await this.SeedFullItemAsync(MediaType.Image);

		var commands = await this.CaptureCommandsAsync(items => items.OrderBy(x => x.ModifiedTime).ThenBy(x => x.MediaItemId).Take(10));

		var sql = commands.First();
		sql.ShouldContain("LIMIT");
		MetadataJsonEachRegex().Replace(sql, string.Empty).ShouldNotContain("\"Metadata\"");
	}

	/// <summary>
	/// 絞り込みと並び替えを、ファイル本体のクエリで 1 回だけ行うことを検証します。
	/// 関連テーブルのクエリにも条件が入ると、重い条件ではそのぶん時間が延びます。
	/// </summary>
	[Fact]
	public async Task StreamListItemsAsync_AppliesFilterAndSortOnlyOnce() {
		await this.SeedFullItemAsync(MediaType.Image);

		var commands = await this.CaptureCommandsAsync(items => items.Where(x => x.Description == "説明").OrderBy(x => x.ModifiedTime).ThenBy(x => x.MediaItemId).Take(10));

		commands.Count.ShouldBe(2);
		commands.Count(x => x.Contains("'説明'")).ShouldBe(1);
		commands.Count(x => x.Contains("ORDER BY")).ShouldBe(1);
	}

	/// <summary>
	/// タグを何回かに分けて読み込む件数でも、並び順を保ち、それぞれのファイルに付いているタグだけを読み込むことを検証します。
	/// </summary>
	[Fact]
	public async Task StreamListItemsAsync_ManyItems_KeepsOrderAndTagsOfEachItem() {
		const int count = 1001;
		await using (var seedDb = await this._dbFactory.CreateDbContextAsync()) {
			seedDb.Tags.AddRange(Enumerable.Range(1, 3).Select(id => new Tag { TagId = id, TagName = $"tag{id}", Detail = string.Empty, TagAliases = [] }));
			seedDb.MediaItems.AddRange(Enumerable.Range(1, count).Select(id => new MediaItem {
				MediaItemId = id,
				MediaType = MediaType.Image,
				DirectoryPath = "/photos",
				FilePath = $"/photos/{id}.jpg",
				Description = string.Empty,
				IsUnderFolderGroup = false,
				MediaItemTags = [.. ExpectedTagIds(id).Select(tagId => new MediaItemTag { MediaItemId = id, TagId = tagId })]
			}));
			await seedDb.SaveChangesAsync();
		}

		await using var db = await this._dbFactory.CreateDbContextAsync();
		var items = await ReadAsync(db, db.MediaItems.AsNoTracking().OrderByDescending(x => x.MediaItemId));

		items.Select(x => x.MediaItemId).ShouldBe(Enumerable.Range(1, count).Reverse().Select(x => (long)x));
		foreach (var item in items) {
			item.MediaItemTags.Select(x => x.TagId).Order().ShouldBe(ExpectedTagIds(item.MediaItemId));
		}

		// 0 件・1 件・複数のタグが付いたファイルが混ざるようにする
		static IEnumerable<int> ExpectedTagIds(long id) {
			return Enumerable.Range(1, (int)(id % 4));
		}
	}

	/// <summary>
	/// 一覧用のクエリを実行し、発行された SQL を実行順に取得します。
	/// </summary>
	/// <param name="buildQuery">絞り込みと並び替えを適用する処理</param>
	/// <returns>発行された SQL</returns>
	private async Task<List<string>> CaptureCommandsAsync(Func<IQueryable<MediaItem>, IQueryable<MediaItem>> buildQuery) {
		var commands = new List<string>();
		await using var source = await this._dbFactory.CreateDbContextAsync();
		await using var db = new MediaDeckDbContext(new DbContextOptionsBuilder<MediaDeckDbContext>()
			.UseSqlite(source.Database.GetConnectionString())
			.LogTo(commands.Add, [RelationalEventId.CommandExecuted])
			.Options);
		await ReadAsync(db, buildQuery(db.MediaItems.AsNoTracking()));
		return commands;
	}

	/// <summary>
	/// 一覧用のクエリの結果をすべて読み込みます。
	/// </summary>
	/// <param name="db">データベースコンテキスト</param>
	/// <param name="query">絞り込みと並び替えを適用したクエリ</param>
	/// <returns>読み込んだメディアアイテム</returns>
	private static async Task<List<MediaItem>> ReadAsync(MediaDeckDbContext db, IQueryable<MediaItem> query) {
		var result = new List<MediaItem>();
		await foreach (var item in MediaItemListQuery.StreamListItemsAsync(db, query, CancellationToken.None)) {
			result.Add(item);
		}
		return result;
	}

	/// <summary>
	/// モデルの公開プロパティを、比較しやすい「名前=値」の一覧にします。
	/// </summary>
	/// <param name="model">対象のモデル</param>
	/// <returns>プロパティの名前と値の一覧</returns>
	private static string[] Describe(IMediaItemModel model) {
		return model.GetType()
			.GetProperties(BindingFlags.Public | BindingFlags.Instance)
			.Where(x => x.Name != nameof(IMediaItemModel.Changed) && x.GetIndexParameters().Length == 0)
			.OrderBy(x => x.Name, StringComparer.Ordinal)
			.Select(x => $"{x.Name}={DescribeValue(x.GetValue(model))}")
			.ToArray();
	}

	/// <summary>
	/// プロパティの値を文字列にします。
	/// </summary>
	/// <param name="value">プロパティの値</param>
	/// <returns>値を表す文字列</returns>
	private static string DescribeValue(object? value) {
		return value switch {
			null => "(null)",
			ILocation location => $"{location.Latitude},{location.Longitude},{location.Altitude}",
			Attributes<string> attributes => string.Join(";", attributes.Select(x => $"{x.Title}:{x.Value}")),
			IEnumerable<ITagModel> tags => string.Join(";", tags.Select(x => x.TagId)),
			_ => value.ToString() ?? string.Empty
		};
	}

	/// <summary>
	/// すべての列に既定値ではない値を入れたメディアアイテムを、タグと種別ごとのテーブルを含めて 1 件追加します。
	/// </summary>
	/// <param name="mediaType">メディア種別</param>
	private async Task SeedFullItemAsync(MediaType mediaType) {
		var filePath = Path.Combine(Path.GetTempPath(), "sample.dat");
		var item = new MediaItem {
			MediaType = mediaType,
			DirectoryPath = Path.GetDirectoryName(filePath)!,
			FilePath = filePath,
			Description = "説明",
			IsUnderFolderGroup = true,
			VideoFile = new VideoFile { Duration = 12.5, ThumbnailTime = 3.5, ResumeTime = 6.5 },
			PdfFile = new PdfFile { ThumbnailPage = 4 },
			ArchiveFile = new ArchiveFile { ThumbnailEntry = "001.jpg" },
			FolderGroupFile = new FolderGroupFile { ThumbnailItemPath = "child.jpg" },
			Position = new Position { Latitude = 35.5, Longitude = 139.5 },
			Metadata = new MediaMetadata {
				Entries = [
					new() { Key = "Exif/Make", Value = "Sony" },
					new() { Key = "PageCount", Value = "7" }
				]
			}
		};
		await using var db = await this._dbFactory.CreateDbContextAsync();
		foreach (var column in db.Model.FindEntityType(typeof(MediaItem))!.GetProperties().Select(x => x.PropertyInfo).OfType<PropertyInfo>()) {
			if (column.GetValue(item) is { } current && !current.Equals(GetDefault(column.PropertyType))) {
				continue;
			}
			if (CreateSampleValue(column) is { } sample) {
				column.SetValue(item, sample);
			}
		}
		item.Latitude = item.Position.Latitude;
		item.Longitude = item.Position.Longitude;
		item.MediaItemTags = [new MediaItemTag { Tag = new Tag { TagId = 1, TagName = "旅行", Detail = string.Empty, TagAliases = [] } }];
		db.MediaItems.Add(item);
		await db.SaveChangesAsync();
	}

	/// <summary>
	/// 型の既定値を取得します。
	/// </summary>
	/// <param name="type">対象の型</param>
	/// <returns>既定値</returns>
	private static object? GetDefault(Type type) {
		return type.IsValueType ? Activator.CreateInstance(type) : null;
	}

	/// <summary>
	/// 列の型に合わせて、既定値ではない値を作ります。
	/// </summary>
	/// <param name="column">対象の列</param>
	/// <returns>列に入れる値</returns>
	private static object? CreateSampleValue(PropertyInfo column) {
		var type = Nullable.GetUnderlyingType(column.PropertyType) ?? column.PropertyType;
		// 列ごとに違う値にして、別の列の値が入った場合も見つけられるようにする
		var seed = (column.Name.Sum(x => x) % 1000) + 1;
		return type switch {
			_ when type == typeof(string) => column.Name,
			_ when type == typeof(bool) => true,
			_ when type == typeof(int) => seed,
			_ when type == typeof(long) => (long)seed,
			_ when type == typeof(double) => (double)seed,
			_ when type == typeof(DateTime) => new DateTime(2024, 1, 1).AddHours(seed),
			_ when type == typeof(FileHealthStatus) => FileHealthStatus.ReadError,
			// 種別の Image のように、既定値がそのまま正しい値の列は変えない
			_ when type.IsEnum => null,
			_ => throw new NotSupportedException($"{column.Name} の型に対応する値を追加してください。")
		};
	}

	/// <summary>
	/// メタデータの項目を展開する <c>json_each</c> の呼び出しに一致する正規表現。
	/// </summary>
	/// <returns>正規表現。</returns>
	[GeneratedRegex(@"json_each\(""\w+""\.""Metadata""")]
	private static partial Regex MetadataJsonEachRegex();
}