using System.Data.Common;
using System.Runtime.CompilerServices;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Tables;
using MediaDeck.Composition.Tables.Metadata;

using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Logging;

namespace MediaDeck.Composition.Database;

/// <summary>
/// コンストラクタ
/// </summary>
/// <param name="dbContextOptions"></param>
public class MediaDeckDbContext(DbContextOptions dbContextOptions) : DbContext(dbContextOptions) {
	private const string GetFileExtensionFunctionName = "GET_FILE_EXTENSION";
	private const string ParseMetadataNumberFunctionName = "PARSE_METADATA_NUMBER";
	private const string ParseMetadataDateTicksFunctionName = "PARSE_METADATA_DATE_TICKS";
	private static readonly SqliteCustomFunctionsInterceptor CustomFunctionsInterceptor = new();

	/// <summary>
	/// メタデータ値文字列から指定した種別の数値を解析します。
	/// SQLite スカラー関数およびインメモリ判定の両方で共通利用されます。
	/// </summary>
	/// <param name="value">メタデータ値文字列。</param>
	/// <param name="kind">メタデータ値の種別。</param>
	/// <returns>解析できた数値。解析できない場合は <c>null</c>。</returns>
	public static double? ParseMetadataNumber(string? value, MetadataValueKind kind) {
		return MetadataValueParser.TryParseNumber(value, kind);
	}

	/// <summary>
	/// メタデータ値文字列から日時の Ticks を解析します。
	/// SQLite スカラー関数およびインメモリ判定の両方で共通利用されます。
	/// </summary>
	/// <param name="value">メタデータ値文字列。</param>
	/// <returns>解析できた日時の Ticks。解析できない場合は <c>null</c>。</returns>
	public static long? ParseMetadataDateTicks(string? value) {
		return MetadataValueParser.TryParseDateTicks(value);
	}

	/// <summary>
	/// ファイルパスとメディア種別から、グルーピング用の小文字拡張子（ドット付き、FolderGroup や拡張子なしの場合は空文字）を取得します。
	/// SQLite スカラー関数およびインメモリ判定の両方で共通利用されます。
	/// </summary>
	/// <param name="filePath">ファイルパス。</param>
	/// <param name="mediaType">メディア種別。</param>
	/// <returns>小文字の拡張子、または空文字。</returns>
	public static string GetFileExtension(string? filePath, MediaType mediaType) {
		if (mediaType == MediaType.FolderGroup || string.IsNullOrEmpty(filePath)) {
			return string.Empty;
		}
		var ext = Path.GetExtension(filePath);
		return string.IsNullOrEmpty(ext) ? string.Empty : ext.ToLowerInvariant();
	}
	/// <summary>
	/// メディアアイテムテーブル
	/// </summary>
	public DbSet<MediaItem> MediaItems {
		get;
		set;
	} = null!;

	/// <summary>
	/// メディアアイテムテーブル
	/// </summary>
	public DbSet<ImageFile> ImageFiles {
		get;
		set;
	} = null!;

	/// <summary>
	/// メディアアイテムテーブル
	/// </summary>
	public DbSet<VideoFile> VideoFiles {
		get;
		set;
	} = null!;

	/// <summary>
	/// PDF ファイルテーブル
	/// </summary>
	public DbSet<PdfFile> PdfFiles {
		get;
		set;
	} = null!;

	/// <summary>
	/// アーカイブファイルテーブル
	/// </summary>
	public DbSet<ArchiveFile> ArchiveFiles {
		get;
		set;
	} = null!;

	/// <summary>
	/// フォルダグループテーブル
	/// </summary>
	public DbSet<FolderGroupFile> FolderGroupFiles {
		get;
		set;
	} = null!;

	/// <summary>
	/// 位置情報テーブル
	/// </summary>
	public DbSet<Position> Positions {
		get;
		set;
	} = null!;

	/// <summary>
	/// 位置情報(住所)テーブル
	/// </summary>
	public DbSet<PositionAddress> PositionAddresses {
		get;
		set;
	} = null!;

	/// <summary>
	/// 位置情報(別名)テーブル
	/// </summary>
	public DbSet<PositionNameDetail> PositionNameDetails {
		get;
		set;
	} = null!;

	/// <summary>
	/// タグテーブル
	/// </summary>
	public DbSet<Tag> Tags {
		get;
		set;
	} = null!;

	/// <summary>
	/// タグ別名テーブル
	/// </summary>
	public DbSet<TagAlias> TagAliases {
		get;
		set;
	} = null!;

	/// <summary>
	/// タグ分類テーブル
	/// </summary>
	public DbSet<TagCategory> TagCategories {
		get;
		set;
	} = null!;

	/// <summary>
	/// メディアアイテム・タグ中間テーブル
	/// </summary>
	public DbSet<MediaItemTag> MediaItemTags {
		get;
		set;
	} = null!;

	/// <summary>
	/// アルバムテーブル
	/// </summary>
	public DbSet<Album> Albums {
		get;
		set;
	} = null!;

	/// <summary>
	/// メディアアイテム・アルバム中間テーブル
	/// </summary>
	public DbSet<MediaItemAlbum> MediaItemAlbums {
		get;
		set;
	} = null!;

	/// <summary>
	/// メディアアイテム閲覧履歴テーブル
	/// </summary>
	public DbSet<MediaItemViewHistory> MediaItemViewHistories {
		get;
		set;
	} = null!;

	/// <summary>
	/// カスタムプロパティテーブル
	/// </summary>
	public DbSet<CustomProperty> CustomProperties {
		get;
		set;
	} = null!;

	/// <summary>
	/// カスタムプロパティの選択肢テーブル
	/// </summary>
	public DbSet<CustomPropertyChoice> CustomPropertyChoices {
		get;
		set;
	} = null!;

	/// <summary>
	/// メディアアイテムに入れたカスタムプロパティの値のテーブル
	/// </summary>
	public DbSet<MediaItemCustomProperty> MediaItemCustomProperties {
		get;
		set;
	} = null!;

	/// <summary>
	/// データベースバージョン
	/// </summary>
	public DbSet<DbVersion> DbVersions {
		get;
		set;
	} = null!;

	/// <summary>
	/// テーブル設定
	/// </summary>
	/// <param name="modelBuilder"></param>
	protected override void OnModelCreating(ModelBuilder modelBuilder) {
		// Primary Keys
		modelBuilder.Entity<MediaItem>().HasKey(mf => mf.MediaItemId);
		modelBuilder.Entity<ImageFile>().HasKey(i => i.MediaItemId);
		modelBuilder.Entity<VideoFile>().HasKey(v => v.MediaItemId);
		modelBuilder.Entity<PdfFile>().HasKey(p => p.MediaItemId);
		modelBuilder.Entity<ArchiveFile>().HasKey(a => a.MediaItemId);
		modelBuilder.Entity<FolderGroupFile>().HasKey(f => f.MediaItemId);
		modelBuilder.Entity<Position>().HasKey(p => new { p.Latitude, p.Longitude });
		modelBuilder.Entity<PositionAddress>().HasKey(pa => new { pa.Latitude, pa.Longitude, pa.Type });
		modelBuilder.Entity<PositionNameDetail>().HasKey(pnd => new { pnd.Latitude, pnd.Longitude, pnd.Desc });
		modelBuilder.Entity<MediaItemTag>().HasKey(mft => new { mft.MediaItemId, mft.TagId });
		modelBuilder.Entity<Tag>().HasKey(t => t.TagId);
		modelBuilder.Entity<TagAlias>().HasKey(ta => new { ta.TagId, ta.TagAliasId });
		modelBuilder.Entity<TagCategory>().HasKey(tc => tc.TagCategoryId);
		modelBuilder.Entity<Album>().HasKey(a => a.AlbumId);
		modelBuilder.Entity<MediaItemAlbum>().HasKey(mia => new { mia.MediaItemId, mia.AlbumId });
		modelBuilder.Entity<MediaItemViewHistory>().HasKey(h => h.MediaItemViewHistoryId);
		modelBuilder.Entity<CustomProperty>().HasKey(x => x.CustomPropertyId);
		modelBuilder.Entity<CustomPropertyChoice>().HasKey(x => x.CustomPropertyChoiceId);
		modelBuilder.Entity<MediaItemCustomProperty>().HasKey(x => new { x.MediaItemId, x.CustomPropertyId, x.Seq });
		modelBuilder.Entity<DbVersion>().HasKey(x => x.Id);

		// Index
		modelBuilder.Entity<MediaItem>()
			.Property(m => m.HealthStatus)
			.HasDefaultValue(FileHealthStatus.Normal);

		modelBuilder.Entity<MediaItem>()
			.Property(m => m.IsFavorite)
			.HasDefaultValue(false);

		modelBuilder.Entity<MediaItem>()
			.HasIndex(x => x.FilePath)
			.IsUnique();

		modelBuilder.Entity<MediaItem>()
			.HasIndex(x => x.FullHash);

		modelBuilder.Entity<MediaItem>()
			.HasIndex(x => x.DirectoryPath);

		modelBuilder.Entity<MediaItem>()
			.HasIndex(x => new { x.PreHash, x.IsExists });

		modelBuilder.Entity<MediaItemViewHistory>()
			.HasIndex(x => x.MediaItemId);

		modelBuilder.Entity<MediaItemViewHistory>()
			.HasIndex(x => new { x.ViewedTime, x.MediaItemId });

		modelBuilder.Entity<Tag>()
			.HasIndex(x => x.TagName)
			.IsUnique();

		modelBuilder.Entity<CustomProperty>()
			.HasIndex(x => x.PropertyName)
			.IsUnique();

		modelBuilder.Entity<CustomPropertyChoice>()
			.HasIndex(x => new { x.CustomPropertyId, x.ChoiceName })
			.IsUnique();

		// 選択肢やプロパティだけのインデックスにすると、ファイルごとの検索でその値を持つ全行をたどる計画が選ばれ、件数が多いと終わらなくなるため、ファイルの ID も含める
		modelBuilder.Entity<MediaItemCustomProperty>()
			.HasIndex(x => new { x.CustomPropertyId, x.MediaItemId });

		modelBuilder.Entity<MediaItemCustomProperty>()
			.HasIndex(x => new { x.CustomPropertyChoiceId, x.MediaItemId });

		// Relation
		modelBuilder.Entity<ImageFile>()
			.HasOne(i => i.MediaItem)
			.WithOne(m => m.ImageFile)
			.OnDelete(DeleteBehavior.Cascade);

		modelBuilder.Entity<VideoFile>()
			.HasOne(v => v.MediaItem)
			.WithOne(m => m.VideoFile)
			.OnDelete(DeleteBehavior.Cascade);

		modelBuilder.Entity<PdfFile>()
			.HasOne(p => p.MediaItem)
			.WithOne(m => m.PdfFile)
			.OnDelete(DeleteBehavior.Cascade);

		modelBuilder.Entity<ArchiveFile>()
			.HasOne(a => a.MediaItem)
			.WithOne(m => m.ArchiveFile)
			.OnDelete(DeleteBehavior.Cascade);

		modelBuilder.Entity<FolderGroupFile>()
			.HasOne(f => f.MediaItem)
			.WithOne(m => m.FolderGroupFile)
			.OnDelete(DeleteBehavior.Cascade);

		modelBuilder.Entity<Position>()
			.HasMany(p => p.MediaItems)
			.WithOne(m => m.Position!)
			.HasForeignKey(p => new { p.Latitude, p.Longitude })
			.OnDelete(DeleteBehavior.ClientSetNull);

		modelBuilder.Entity<PositionAddress>()
			.HasOne(pa => pa.Position)
			.WithMany(p => p.Addresses)
			.HasForeignKey(p => new { p.Latitude, p.Longitude })
			.OnDelete(DeleteBehavior.Cascade);

		modelBuilder.Entity<PositionNameDetail>()
			.HasOne(pnd => pnd.Position)
			.WithMany(p => p.NameDetails)
			.HasForeignKey(p => new { p.Latitude, p.Longitude })
			.OnDelete(DeleteBehavior.Cascade);

		modelBuilder.Entity<MediaItemTag>()
			.HasOne(mft => mft.MediaItem)
			.WithMany(mf => mf.MediaItemTags)
			.OnDelete(DeleteBehavior.Cascade);

		modelBuilder.Entity<MediaItemTag>()
			.HasOne(mft => mft.Tag)
			.WithMany(t => t.MediaItemTags)
			.OnDelete(DeleteBehavior.Cascade);

		modelBuilder.Entity<TagAlias>()
			.HasOne(t => t.Tag)
			.WithMany(t => t.TagAliases)
			.OnDelete(DeleteBehavior.Cascade);

		modelBuilder.Entity<Tag>()
			.HasOne<Tag>()
			.WithMany()
			.HasForeignKey(t => t.ParentTagId)
			.IsRequired(false)
			.OnDelete(DeleteBehavior.SetNull);

		modelBuilder.Entity<TagCategory>()
			.HasMany(tc => tc.Tags)
			.WithOne(t => t.TagCategory!)
			.HasForeignKey(t => t.TagCategoryId)
			.IsRequired(false)
			.OnDelete(DeleteBehavior.SetNull);

		modelBuilder.Entity<MediaItem>()
			.ComplexProperty(m => m.Metadata, b => {
				b.ToJson();
				b.ComplexCollection(m => m.Entries);
			});

		// MediaItemAdditionalInfo は現在プロパティを持たないため、ComplexProperty にするとモデル検証エラーとなる。
		// 単一 Owned Entity は警告対象外のため OwnsOne(...).ToJson() を維持する。
		modelBuilder.Entity<MediaItem>()
			.OwnsOne(m => m.AdditionalInfo, b => {
				b.ToJson();
			});

		modelBuilder.Entity<Album>()
			.HasIndex(a => a.Path)
			.IsUnique();

		modelBuilder.Entity<MediaItemAlbum>()
			.HasOne(mia => mia.MediaItem)
			.WithMany(m => m.MediaItemAlbums)
			.OnDelete(DeleteBehavior.Cascade);

		modelBuilder.Entity<MediaItemAlbum>()
			.HasOne(mia => mia.Album)
			.WithMany(a => a.MediaItemAlbums)
			.OnDelete(DeleteBehavior.Cascade);

		modelBuilder.Entity<MediaItemViewHistory>()
			.HasOne(h => h.MediaItem)
			.WithMany(m => m.ViewHistories)
			.OnDelete(DeleteBehavior.Cascade);

		modelBuilder.Entity<CustomPropertyChoice>()
			.HasOne(x => x.CustomProperty)
			.WithMany(x => x.Choices)
			.HasForeignKey(x => x.CustomPropertyId)
			.OnDelete(DeleteBehavior.Cascade);

		modelBuilder.Entity<MediaItemCustomProperty>()
			.HasOne(x => x.MediaItem)
			.WithMany(x => x.MediaItemCustomProperties)
			.HasForeignKey(x => x.MediaItemId)
			.OnDelete(DeleteBehavior.Cascade);

		modelBuilder.Entity<MediaItemCustomProperty>()
			.HasOne(x => x.CustomProperty)
			.WithMany(x => x.MediaItemCustomProperties)
			.HasForeignKey(x => x.CustomPropertyId)
			.OnDelete(DeleteBehavior.Cascade);

		modelBuilder.Entity<MediaItemCustomProperty>()
			.HasOne(x => x.CustomPropertyChoice)
			.WithMany()
			.HasForeignKey(x => x.CustomPropertyChoiceId)
			.IsRequired(false)
			.OnDelete(DeleteBehavior.Cascade);

		var getFileExtensionMethod = typeof(MediaDeckDbContext).GetMethod(
			nameof(GetFileExtension),
			[typeof(string), typeof(MediaType)])!;
		modelBuilder.HasDbFunction(getFileExtensionMethod)
			.HasName(GetFileExtensionFunctionName)
			.IsBuiltIn(false);

		var parseMetadataNumberMethod = typeof(MediaDeckDbContext).GetMethod(
			nameof(ParseMetadataNumber),
			[typeof(string), typeof(MetadataValueKind)])!;
		modelBuilder.HasDbFunction(parseMetadataNumberMethod)
			.HasName(ParseMetadataNumberFunctionName)
			.IsBuiltIn(false);

		var parseMetadataDateTicksMethod = typeof(MediaDeckDbContext).GetMethod(
			nameof(ParseMetadataDateTicks),
			[typeof(string)])!;
		modelBuilder.HasDbFunction(parseMetadataDateTicksMethod)
			.HasName(ParseMetadataDateTicksFunctionName)
			.IsBuiltIn(false);
	}

	protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder) {
		configurationBuilder.Properties<string>().UseCollation("NOCASE");
		base.ConfigureConventions(configurationBuilder);
	}

	/// <inheritdoc />
	protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder) {
		base.OnConfiguring(optionsBuilder);
		optionsBuilder.AddInterceptors(CustomFunctionsInterceptor);

		optionsBuilder.ConfigureWarnings(warnings => {
			// SQL 実行ログは Debug レベルへ格下げし、Release ビルドでは出力されないようにする。
			// Debug ビルドで Database.Command の Debug ログを有効化した際に冗長なコマンド準備/リーダー解放ログが混ざらないよう、
			// 同カテゴリの詳細イベントは Trace レベルへ格下げする。
			warnings.Log(
				(RelationalEventId.CommandExecuted, LogLevel.Debug),
				(RelationalEventId.CommandCanceled, LogLevel.Debug),
				(RelationalEventId.CommandCreating, LogLevel.Trace),
				(RelationalEventId.CommandCreated, LogLevel.Trace),
				(RelationalEventId.CommandInitialized, LogLevel.Trace),
				(RelationalEventId.CommandExecuting, LogLevel.Trace),
				(RelationalEventId.DataReaderClosing, LogLevel.Trace),
				(RelationalEventId.DataReaderDisposing, LogLevel.Trace));
		});
	}

	/// <summary>
	/// SQLite 接続へカスタムスカラー関数（<see cref="GetFileExtensionFunctionName"/> 等）を自動登録するインターセプター。
	/// </summary>
	private sealed class SqliteCustomFunctionsInterceptor : DbConnectionInterceptor, IDbCommandInterceptor {
		private static readonly object Marker = new();
		private readonly ConditionalWeakTable<SqliteConnection, object> _registeredConnections = new();

		/// <inheritdoc />
		public override void ConnectionOpened(DbConnection connection, ConnectionEndEventData eventData) {
			base.ConnectionOpened(connection, eventData);
			this.EnsureRegistered(connection);
		}

		/// <inheritdoc />
		public override Task ConnectionOpenedAsync(DbConnection connection, ConnectionEndEventData eventData, CancellationToken cancellationToken = default) {
			this.EnsureRegistered(connection);
			return base.ConnectionOpenedAsync(connection, eventData, cancellationToken);
		}

		/// <inheritdoc />
		public InterceptionResult<DbDataReader> ReaderExecuting(
			DbCommand command,
			CommandEventData eventData,
			InterceptionResult<DbDataReader> result) {
			this.EnsureRegistered(command.Connection);
			return result;
		}

		/// <inheritdoc />
		public ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
			DbCommand command,
			CommandEventData eventData,
			InterceptionResult<DbDataReader> result,
			CancellationToken cancellationToken = default) {
			this.EnsureRegistered(command.Connection);
			return ValueTask.FromResult(result);
		}

		/// <summary>
		/// 未登録の <see cref="SqliteConnection"/> に対してカスタム関数を登録します。
		/// </summary>
		/// <param name="connection">対象のデータベース接続。</param>
		private void EnsureRegistered(DbConnection? connection) {
			if (connection is not SqliteConnection sqliteConnection) {
				return;
			}
			if (this._registeredConnections.TryGetValue(sqliteConnection, out _)) {
				return;
			}
			sqliteConnection.CreateFunction<string?, long, string>(
				GetFileExtensionFunctionName,
				static (path, type) => GetFileExtension(path, (MediaType)type),
				isDeterministic: true);
			sqliteConnection.CreateFunction<string?, long, double?>(
				ParseMetadataNumberFunctionName,
				static (value, kind) => ParseMetadataNumber(value, (MetadataValueKind)kind),
				isDeterministic: true);
			sqliteConnection.CreateFunction<string?, long?>(
				ParseMetadataDateTicksFunctionName,
				static value => ParseMetadataDateTicks(value),
				isDeterministic: true);
			this._registeredConnections.AddOrUpdate(sqliteConnection, Marker);
		}
	}
}