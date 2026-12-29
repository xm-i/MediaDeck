using Microsoft.EntityFrameworkCore;

namespace MediaDeck.Composition.Database.Migrations;

/// <summary>
/// カスタムプロパティのテーブル（<c>CustomProperties</c>、<c>CustomPropertyChoices</c>、<c>MediaItemCustomProperties</c>）を追加するマイグレーション（バージョン 15）。
/// 空のテーブルを足すだけで、今のテーブルとデータは変えません。
/// </summary>
public sealed class Migration015AddCustomProperties : IDatabaseMigration {
	/// <inheritdoc />
	public int TargetVersion {
		get {
			return 15;
		}
	}

	/// <inheritdoc />
	public string Description {
		get {
			return "カスタムプロパティのテーブル（定義・選択肢・ファイルの値）を追加";
		}
	}

	/// <inheritdoc />
	public async Task ApplyAsync(MediaDeckDbContext dbContext, CancellationToken cancellationToken = default) {
		ArgumentNullException.ThrowIfNull(dbContext);

		await dbContext.Database.ExecuteSqlRawAsync(
			"""
			CREATE TABLE IF NOT EXISTS "CustomProperties" (
				"CustomPropertyId" INTEGER NOT NULL CONSTRAINT "PK_CustomProperties" PRIMARY KEY AUTOINCREMENT,
				"PropertyName" TEXT COLLATE "NOCASE" NOT NULL,
				"ValueType" INTEGER NOT NULL,
				"IsArray" INTEGER NOT NULL,
				"MinValue" REAL NULL,
				"MaxValue" REAL NULL,
				"SortOrder" INTEGER NOT NULL
			);
			CREATE TABLE IF NOT EXISTS "CustomPropertyChoices" (
				"CustomPropertyChoiceId" INTEGER NOT NULL CONSTRAINT "PK_CustomPropertyChoices" PRIMARY KEY AUTOINCREMENT,
				"CustomPropertyId" INTEGER NOT NULL,
				"ChoiceName" TEXT COLLATE "NOCASE" NOT NULL,
				"SortOrder" INTEGER NOT NULL,
				CONSTRAINT "FK_CustomPropertyChoices_CustomProperties_CustomPropertyId" FOREIGN KEY ("CustomPropertyId") REFERENCES "CustomProperties" ("CustomPropertyId") ON DELETE CASCADE
			);
			CREATE TABLE IF NOT EXISTS "MediaItemCustomProperties" (
				"MediaItemId" INTEGER NOT NULL,
				"CustomPropertyId" INTEGER NOT NULL,
				"Seq" INTEGER NOT NULL,
				"Value" TEXT COLLATE "NOCASE" NULL,
				"NumberValue" REAL NULL,
				"CustomPropertyChoiceId" INTEGER NULL,
				CONSTRAINT "PK_MediaItemCustomProperties" PRIMARY KEY ("MediaItemId", "CustomPropertyId", "Seq"),
				CONSTRAINT "FK_MediaItemCustomProperties_CustomProperties_CustomPropertyId" FOREIGN KEY ("CustomPropertyId") REFERENCES "CustomProperties" ("CustomPropertyId") ON DELETE CASCADE,
				CONSTRAINT "FK_MediaItemCustomProperties_CustomPropertyChoices_CustomPropertyChoiceId" FOREIGN KEY ("CustomPropertyChoiceId") REFERENCES "CustomPropertyChoices" ("CustomPropertyChoiceId") ON DELETE CASCADE,
				CONSTRAINT "FK_MediaItemCustomProperties_MediaItems_MediaItemId" FOREIGN KEY ("MediaItemId") REFERENCES "MediaItems" ("MediaItemId") ON DELETE CASCADE
			);
			CREATE UNIQUE INDEX IF NOT EXISTS "IX_CustomProperties_PropertyName" ON "CustomProperties" ("PropertyName");
			CREATE UNIQUE INDEX IF NOT EXISTS "IX_CustomPropertyChoices_CustomPropertyId_ChoiceName" ON "CustomPropertyChoices" ("CustomPropertyId", "ChoiceName");
			CREATE INDEX IF NOT EXISTS "IX_MediaItemCustomProperties_CustomPropertyChoiceId_MediaItemId" ON "MediaItemCustomProperties" ("CustomPropertyChoiceId", "MediaItemId");
			CREATE INDEX IF NOT EXISTS "IX_MediaItemCustomProperties_CustomPropertyId_MediaItemId" ON "MediaItemCustomProperties" ("CustomPropertyId", "MediaItemId");
			""",
			cancellationToken).ConfigureAwait(false);
	}
}