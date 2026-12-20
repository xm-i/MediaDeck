using Microsoft.EntityFrameworkCore;

namespace MediaDeck.Composition.Database.Migrations;

/// <summary>
/// PDF のサムネイルのページ（<c>PdfFiles.ThumbnailPage</c>）と、アーカイブのサムネイルのエントリ
/// （<c>ArchiveFiles.ThumbnailEntry</c>）を記録するテーブルを追加するマイグレーション（バージョン 10）。
/// 既存の PDF・アーカイブには行を作らず、サムネイルの位置は不明のままにします
/// （一括再生成で 1 ページ目以外にしたものがあり得るため、1 ページ目とみなして埋めない）。
/// </summary>
public sealed class Migration010AddPdfAndArchiveFiles : IDatabaseMigration {
	/// <summary>
	/// <c>PdfFiles</c> テーブルを作る SQL。<c>EnsureCreatedAsync()</c> が作る定義と同じにする。
	/// </summary>
	private const string CreatePdfFilesSql = """
		CREATE TABLE IF NOT EXISTS "PdfFiles" (
		    "MediaItemId" INTEGER NOT NULL CONSTRAINT "PK_PdfFiles" PRIMARY KEY,
		    "ThumbnailPage" INTEGER NULL,
		    CONSTRAINT "FK_PdfFiles_MediaItems_MediaItemId" FOREIGN KEY ("MediaItemId") REFERENCES "MediaItems" ("MediaItemId") ON DELETE CASCADE
		);
		""";

	/// <summary>
	/// <c>ArchiveFiles</c> テーブルを作る SQL。<c>EnsureCreatedAsync()</c> が作る定義と同じにする。
	/// </summary>
	private const string CreateArchiveFilesSql = """
		CREATE TABLE IF NOT EXISTS "ArchiveFiles" (
		    "MediaItemId" INTEGER NOT NULL CONSTRAINT "PK_ArchiveFiles" PRIMARY KEY,
		    "ThumbnailEntry" TEXT COLLATE "NOCASE" NULL,
		    CONSTRAINT "FK_ArchiveFiles_MediaItems_MediaItemId" FOREIGN KEY ("MediaItemId") REFERENCES "MediaItems" ("MediaItemId") ON DELETE CASCADE
		);
		""";

	/// <inheritdoc />
	public int TargetVersion {
		get {
			return 10;
		}
	}

	/// <inheritdoc />
	public string Description {
		get {
			return "PDF のサムネイルのページ（PdfFiles）とアーカイブのサムネイルのエントリ（ArchiveFiles）のテーブルを追加";
		}
	}

	/// <inheritdoc />
	public async Task ApplyAsync(MediaDeckDbContext dbContext, CancellationToken cancellationToken = default) {
		ArgumentNullException.ThrowIfNull(dbContext);

		// CREATE TABLE IF NOT EXISTS のため、途中まで適用済みの DB に再実行しても冪等
		await dbContext.Database.ExecuteSqlRawAsync(CreatePdfFilesSql, cancellationToken).ConfigureAwait(false);
		await dbContext.Database.ExecuteSqlRawAsync(CreateArchiveFilesSql, cancellationToken).ConfigureAwait(false);
	}
}