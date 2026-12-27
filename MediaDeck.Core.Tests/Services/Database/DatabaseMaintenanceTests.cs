using MediaDeck.Composition.Database;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Tables;
using MediaDeck.Core.Services.Database;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Shouldly;

namespace MediaDeck.Core.Tests.Services.Database;

/// <summary>
/// <see cref="DatabaseMaintenance"/> の単体テスト。
/// </summary>
public sealed class DatabaseMaintenanceTests : IDisposable {
	private readonly string _tempDir;
	private readonly DbContextOptions<MediaDeckDbContext> _options;

	/// <summary>
	/// テスト用の一時ディレクトリとファイル DB を初期化します。
	/// </summary>
	public DatabaseMaintenanceTests() {
		this._tempDir = Path.Combine(Path.GetTempPath(), $"MediaDeck_MaintenanceTests_{Guid.NewGuid():N}");
		Directory.CreateDirectory(this._tempDir);
		var builder = new SqliteConnectionStringBuilder { DataSource = Path.Combine(this._tempDir, "maintenance.db") };
		this._options = new DbContextOptionsBuilder<MediaDeckDbContext>()
			.UseSqlite(builder.ConnectionString)
			.Options;
		using var db = new MediaDeckDbContext(this._options);
		db.Database.EnsureCreated();
	}

	/// <summary>
	/// テストで使用した一時ディレクトリを削除します。
	/// </summary>
	public void Dispose() {
		SqliteConnection.ClearAllPools();
		if (Directory.Exists(this._tempDir)) {
			TestFiles.DeleteDirectory(this._tempDir);
		}
	}

	/// <summary>
	/// 空きページ率がしきい値以上のときだけ VACUUM すると判定することを検証します。
	/// </summary>
	/// <param name="pageCount">全ページ数。</param>
	/// <param name="freePageCount">空きページ数。</param>
	/// <param name="expected">期待する判定。</param>
	[Theory]
	[InlineData(100, 25, true)]
	[InlineData(100, 24, false)]
	[InlineData(100, 0, false)]
	[InlineData(0, 0, false)]
	public void ShouldVacuum_UsesFreePageRatioThreshold(long pageCount, long freePageCount, bool expected) {
		DatabaseMaintenance.ShouldVacuum(pageCount, freePageCount).ShouldBe(expected);
	}

	/// <summary>
	/// ファイル DB のジャーナルモードを WAL にできることを検証します。
	/// </summary>
	[Fact]
	public void EnableWriteAheadLog_FileDatabase_ReturnsWal() {
		using var db = new MediaDeckDbContext(this._options);

		DatabaseMaintenance.EnableWriteAheadLog(db).ShouldBe("wal");
	}

	/// <summary>
	/// 空きページが少ない DB では VACUUM せず、大量削除で空きページが増えた DB では VACUUM して空きページを解放することを検証します。
	/// </summary>
	[Fact]
	public void OptimizeOnShutdown_VacuumsOnlyWhenManyPagesAreFree() {
		using (var db = new MediaDeckDbContext(this._options)) {
			DatabaseMaintenance.OptimizeOnShutdown(db, NullLogger.Instance).ShouldBeFalse();

			var description = new string('x', 2000);
			db.MediaItems.AddRange(Enumerable.Range(1, 500).Select(i => new MediaItem {
				MediaType = MediaType.Image,
				FilePath = $"file{i}.jpg",
				DirectoryPath = "dir",
				Description = description,
				IsUnderFolderGroup = false,
			}));
			db.SaveChanges();
			db.MediaItems.ExecuteDelete();
		}

		using (var db = new MediaDeckDbContext(this._options)) {
			DatabaseMaintenance.OptimizeOnShutdown(db, NullLogger.Instance).ShouldBeTrue();
			DatabaseMaintenance.OptimizeOnShutdown(db, NullLogger.Instance).ShouldBeFalse();
		}
	}
}