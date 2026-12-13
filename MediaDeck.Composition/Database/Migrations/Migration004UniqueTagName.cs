using Microsoft.EntityFrameworkCore;

namespace MediaDeck.Composition.Database.Migrations;

/// <summary>
/// タグ名を一意にするマイグレーション（バージョン 4）。
/// タグ名の前後の空白を取り除き、空のタグ名には ID から作った名前を付け、同じ名前のタグを最も古いタグへ統合してから一意インデックスを追加します。
/// </summary>
public sealed class Migration004UniqueTagName : IDatabaseMigration {
	/// <summary>
	/// 統合の対応表として使う一時テーブル名。
	/// </summary>
	private const string MergeTable = "TagNameMerge";

	/// <summary>
	/// タグ名の前後から取り除く文字（半角スペース、タブ、改行、全角スペース）を表す SQL 式。
	/// </summary>
	private const string TrimCharacters = "' ' || char(9, 10, 11, 12, 13, 12288)";

	/// <inheritdoc />
	public int TargetVersion {
		get {
			return 4;
		}
	}

	/// <inheritdoc />
	public string Description {
		get {
			return "Tags テーブルの重複したタグ名を統合し、タグ名の一意インデックス（IX_Tags_TagName）を追加";
		}
	}

	/// <inheritdoc />
	public async Task ApplyAsync(MediaDeckDbContext dbContext, CancellationToken cancellationToken = default) {
		ArgumentNullException.ThrowIfNull(dbContext);

		string[] statements = [
			$"""DROP TABLE IF EXISTS temp."{MergeTable}";""",
			// 前後の空白（アプリ側の string.Trim と同様に、タブ・改行・全角スペースを含む）だけが違う名前も同じタグとして扱う
			$"""UPDATE "Tags" SET "TagName" = TRIM("TagName", {TrimCharacters}) WHERE "TagName" <> TRIM("TagName", {TrimCharacters});""",
			// 空の名前は一意にできないため、ID から名前を付ける
			"""UPDATE "Tags" SET "TagName" = '#' || "TagId" WHERE "TagName" = '';""",
			// 同じ名前のタグのうち、最も小さい ID のタグを残す
			$"""
			CREATE TEMP TABLE "{MergeTable}" AS
			SELECT t."TagId" AS "FromId", k."KeepId" AS "ToId"
			FROM "Tags" AS t
			INNER JOIN (SELECT "TagName", MIN("TagId") AS "KeepId" FROM "Tags" GROUP BY "TagName" HAVING COUNT(*) > 1) AS k
				ON k."TagName" = t."TagName"
			WHERE t."TagId" <> k."KeepId";
			""",
			// 残すタグで空の項目は、統合されるタグの値で補う
			$"""
			UPDATE "Tags" SET
				"Ruby" = COALESCE(NULLIF("Ruby", ''), (
					SELECT f."Ruby" FROM "Tags" AS f INNER JOIN temp."{MergeTable}" AS m ON m."FromId" = f."TagId"
					WHERE m."ToId" = "Tags"."TagId" AND COALESCE(f."Ruby", '') <> '' ORDER BY f."TagId" LIMIT 1)),
				"Detail" = CASE WHEN "Detail" <> '' THEN "Detail" ELSE COALESCE((
					SELECT f."Detail" FROM "Tags" AS f INNER JOIN temp."{MergeTable}" AS m ON m."FromId" = f."TagId"
					WHERE m."ToId" = "Tags"."TagId" AND f."Detail" <> '' ORDER BY f."TagId" LIMIT 1), "Detail") END,
				"TagCategoryId" = COALESCE("TagCategoryId", (
					SELECT f."TagCategoryId" FROM "Tags" AS f INNER JOIN temp."{MergeTable}" AS m ON m."FromId" = f."TagId"
					WHERE m."ToId" = "Tags"."TagId" AND f."TagCategoryId" IS NOT NULL ORDER BY f."TagId" LIMIT 1))
			WHERE "TagId" IN (SELECT "ToId" FROM temp."{MergeTable}");
			""",
			// ファイルへのタグ付けを残すタグへ付け替える（既に付いているものは重複させない）
			$"""
			INSERT OR IGNORE INTO "MediaItemTags" ("MediaItemId", "TagId")
			SELECT mit."MediaItemId", m."ToId"
			FROM "MediaItemTags" AS mit INNER JOIN temp."{MergeTable}" AS m ON m."FromId" = mit."TagId";
			""",
			// 別名は残すタグに無いものだけを、番号を振り直して移す
			$"""
			INSERT INTO "TagAliases" ("TagId", "TagAliasId", "Alias", "Ruby")
			SELECT s."ToId", s."BaseId" + ROW_NUMBER() OVER (PARTITION BY s."ToId" ORDER BY s."FromId", s."TagAliasId"), s."Alias", s."Ruby"
			FROM (
				SELECT m."ToId", a."TagId" AS "FromId", a."TagAliasId", a."Alias", a."Ruby",
					COALESCE((SELECT MAX(k."TagAliasId") FROM "TagAliases" AS k WHERE k."TagId" = m."ToId"), -1) AS "BaseId",
					ROW_NUMBER() OVER (PARTITION BY m."ToId", a."Alias" ORDER BY a."TagId", a."TagAliasId") AS "AliasRank"
				FROM "TagAliases" AS a INNER JOIN temp."{MergeTable}" AS m ON m."FromId" = a."TagId"
				WHERE NOT EXISTS (SELECT 1 FROM "TagAliases" AS k WHERE k."TagId" = m."ToId" AND k."Alias" = a."Alias")
					AND a."Alias" <> (SELECT t."TagName" FROM "Tags" AS t WHERE t."TagId" = m."ToId")
			) AS s
			WHERE s."AliasRank" = 1;
			""",
			$"""DELETE FROM "MediaItemTags" WHERE "TagId" IN (SELECT "FromId" FROM temp."{MergeTable}");""",
			$"""DELETE FROM "TagAliases" WHERE "TagId" IN (SELECT "FromId" FROM temp."{MergeTable}");""",
			$"""DELETE FROM "Tags" WHERE "TagId" IN (SELECT "FromId" FROM temp."{MergeTable}");""",
			$"""DROP TABLE temp."{MergeTable}";""",
			"""CREATE UNIQUE INDEX IF NOT EXISTS "IX_Tags_TagName" ON "Tags" ("TagName");"""
		];

		foreach (var statement in statements) {
			await dbContext.Database.ExecuteSqlRawAsync(statement, cancellationToken).ConfigureAwait(false);
		}
	}
}