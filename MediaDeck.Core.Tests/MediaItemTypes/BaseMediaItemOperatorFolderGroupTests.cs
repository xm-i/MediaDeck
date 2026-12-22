using MediaDeck.Composition.Database;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces.Services;
using MediaDeck.Composition.Tables;
using MediaDeck.MediaItemTypes.Base.Models;
using Microsoft.EntityFrameworkCore;
using Shouldly;

namespace MediaDeck.Core.Tests.MediaItemTypes;

/// <summary>
/// <see cref="BaseMediaItemOperator"/> が登録時に行う、フォルダグループの配下かどうかの判定を検証する単体テスト。
/// </summary>
public sealed class BaseMediaItemOperatorFolderGroupTests : IDisposable {
	private static readonly string Root = Path.Combine(Path.GetTempPath(), "MediaDeckFolderGroupTests");
	private readonly SqliteTestDbFactory _dbFactory = new();

	/// <summary>
	/// テスト用リソースを解放します。
	/// </summary>
	public void Dispose() {
		this._dbFactory.Dispose();
	}

	/// <summary>
	/// フォルダグループのフォルダ自身と配下（孫以降を含む）だけが対象になり、
	/// 名前の先頭が同じだけのフォルダ・兄弟・親は対象にならないことを検証します。
	/// </summary>
	/// <param name="relativeDirectory">判定するディレクトリ（テスト用ルートからの相対パス。区切りは <c>/</c>）</param>
	/// <param name="expected">期待する判定結果</param>
	[Theory]
	[InlineData("albums/trip", true)]
	[InlineData("albums/trip/day1", true)]
	[InlineData("albums/trip/day1/morning", true)]
	[InlineData("ALBUMS/Trip/day1", true)]
	[InlineData("albums/trip2", false)]
	[InlineData("albums/trip2/day1", false)]
	[InlineData("albums/other", false)]
	[InlineData("albums", false)]
	[InlineData("trip", false)]
	public async Task GetIsUnderFolderGroup_MatchesOnlyFolderItselfAndDescendants(string relativeDirectory, bool expected) {
		await this.AddItemAsync(MediaType.FolderGroup, ToPath("albums/trip"));
		await this.AddItemAsync(MediaType.Image, ToPath("albums/other/photo.jpg"));

		await using var db = await this._dbFactory.CreateDbContextAsync();
		var result = await TestOperator.IsUnderFolderGroupAsync(db, ToPath(relativeDirectory));

		result.ShouldBe(expected);
	}

	/// <summary>
	/// 何も登録されていない場合やパスが空の場合に、例外にならず対象外と判定されることを検証します。
	/// </summary>
	[Fact]
	public async Task GetIsUnderFolderGroup_WithoutFolderGroupOrPath_ReturnsFalse() {
		await using var db = await this._dbFactory.CreateDbContextAsync();

		(await TestOperator.IsUnderFolderGroupAsync(db, ToPath("albums/trip"))).ShouldBeFalse();
		(await TestOperator.IsUnderFolderGroupAsync(db, string.Empty)).ShouldBeFalse();
	}

	/// <summary>
	/// 判定のクエリが全件走査にならず、<see cref="MediaItem.FilePath"/> のインデックスを使うことを検証します。
	/// </summary>
	[Fact]
	public async Task GetIsUnderFolderGroup_UsesFilePathIndex() {
		using var recorder = new QueryPlanRecorder();
		await using var db = recorder.CreateDbContext();
		await TestOperator.IsUnderFolderGroupAsync(db, ToPath("albums/trip/day1"));

		recorder.Plans.ShouldNotBeEmpty();
		recorder.Plans.ShouldAllBe(x => !x.StartsWith("SCAN m", StringComparison.Ordinal));
		recorder.Plans.ShouldContain(x => x.Contains("IX_MediaItems_FilePath", StringComparison.Ordinal));
	}

	/// <summary>
	/// <c>/</c> 区切りの相対パスを、実行環境の区切り文字を使った絶対パスに変換します。
	/// </summary>
	/// <param name="relativePath">相対パス</param>
	/// <returns>絶対パス</returns>
	private static string ToPath(string relativePath) {
		return Path.Combine([Root, .. relativePath.Split('/')]);
	}

	/// <summary>
	/// メディアアイテムを 1 件追加します。
	/// </summary>
	/// <param name="mediaType">メディア種別</param>
	/// <param name="filePath">ファイルパス</param>
	private async Task AddItemAsync(MediaType mediaType, string filePath) {
		await using var db = await this._dbFactory.CreateDbContextAsync();
		db.MediaItems.Add(new MediaItem {
			MediaType = mediaType,
			DirectoryPath = Path.GetDirectoryName(filePath)!,
			FilePath = filePath,
			Description = string.Empty,
			IsUnderFolderGroup = false
		});
		await db.SaveChangesAsync();
	}

	/// <summary>
	/// 判定処理をテストから呼び出すためのオペレーター。
	/// </summary>
	private abstract class TestOperator(
		IDbContextFactory<MediaDeckDbContext> dbFactory,
		IFileHashUpdaterService hashService,
		IDatabaseWriteCoordinator coordinator)
		: BaseMediaItemOperator(dbFactory, hashService, coordinator, MediaType.Image) {
		/// <summary>
		/// <see cref="BaseMediaItemOperator.GetIsUnderFolderGroup"/> を呼び出します。
		/// </summary>
		/// <param name="db">データベースコンテキスト</param>
		/// <param name="directoryPath">判定対象のディレクトリパス</param>
		/// <returns>判定結果</returns>
		public static Task<bool> IsUnderFolderGroupAsync(MediaDeckDbContext db, string directoryPath) {
			return GetIsUnderFolderGroup(db, directoryPath);
		}
	}
}