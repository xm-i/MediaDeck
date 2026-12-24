using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using MediaDeck.Composition.Database;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces.MediaItemTypes;
using MediaDeck.Composition.Interfaces.MediaItemTypes.Models;
using MediaDeck.Composition.Interfaces.MediaItemTypes.ViewModels;
using MediaDeck.Composition.Tables;
using MediaDeck.MediaItemTypes.Base.Models;
using Microsoft.Extensions.Logging;

namespace MediaDeck.MediaItemTypes.FolderGroup.Models;

/// <summary>
/// フォルダーグループ用のサムネイル選択モデルです。フォルダー内のアイテムからサムネイルを選べます。
/// </summary>
/// <param name="dbFactory">データベースコンテキストファクトリー</param>
/// <param name="logger">ロガー</param>
/// <param name="filePathService">ファイルパスサービス</param>
/// <param name="mediaItemTypeService">メディアアイテム種別サービス</param>
/// <param name="databaseWriteCoordinator">データベース書き込み直列化サービス</param>
[Inject(InjectServiceLifetime.Transient)]
public class FolderGroupThumbnailPickerModel(
	IDbContextFactory<MediaDeckDbContext> dbFactory,
	ILogger<FolderGroupThumbnailPickerModel> logger,
	IFilePathService filePathService,
	IMediaItemTypeService mediaItemTypeService,
	IDatabaseWriteCoordinator databaseWriteCoordinator)
	: BaseThumbnailPickerModel(dbFactory, logger, filePathService, databaseWriteCoordinator) {
	private readonly IDbContextFactory<MediaDeckDbContext> _dbFactory = dbFactory;
	private readonly IFilePathService _filePathService = filePathService;
	private readonly IMediaItemTypeService _mediaItemTypeService = mediaItemTypeService;
	private readonly ILogger<FolderGroupThumbnailPickerModel> _logger = logger;

	/// <summary>
	/// フォルダ内のアイテムリスト
	/// </summary>
	public ObservableList<IMediaItemViewModel> Items { get; } = [];

	/// <summary>
	/// フォルダ内のアイテム一覧を <see cref="Items"/> に読み込みます。対象は <see cref="LoadItemModelsInFolderAsync"/> と同じです。
	/// </summary>
	/// <param name="folderPath">フォルダパス</param>
	public async Task LoadItemsInFolderAsync(string folderPath) {
		var items = (await this.LoadItemModelsInFolderAsync(folderPath))
			.Select(this._mediaItemTypeService.CreateMediaItemViewModel);

		this.Items.Clear();
		this.Items.AddRange(items);
	}

	/// <summary>
	/// フォルダ内のアイテムのモデルを、ファイルパスの順に読み込みます。
	/// フォルダグループの所属判定（<see cref="MediaItem.IsUnderFolderGroup"/>）と同じく、サブフォルダ配下（孫以降）のアイテムも対象とします。
	/// 配下のフォルダグループ自体は子孫アイテムのサムネイルを複製したものなので除外します。
	/// </summary>
	/// <param name="folderPath">フォルダパス</param>
	/// <param name="cancellationToken">キャンセルトークン</param>
	/// <returns>アイテムのモデルの一覧。使い終わったら呼び出し側で破棄します。</returns>
	public async Task<IReadOnlyList<IMediaItemModel>> LoadItemModelsInFolderAsync(string folderPath, CancellationToken cancellationToken = default) {
		await using var db = await this._dbFactory.CreateDbContextAsync(cancellationToken);
		IQueryable<MediaItem> query = db
			.MediaItems
			.AsNoTracking();

		query = query
			.AsSplitQuery()
			.Include(mf => mf.MediaItemTags)
			.ThenInclude(mft => mft.Tag)
			.ThenInclude(t => t.TagCategory)
			.Include(mf => mf.MediaItemTags)
			.ThenInclude(mft => mft.Tag)
			.ThenInclude(t => t.TagAliases)
			.Include(mf => mf.Position);

		query = this._mediaItemTypeService.IncludeTables(query);

		var descendantPrefix = folderPath + Path.DirectorySeparatorChar;
		var records = await query
			.Where(x => x.DirectoryPath == folderPath || x.DirectoryPath.StartsWith(descendantPrefix))
			.Where(x => x.MediaType != MediaType.FolderGroup)
			.OrderBy(x => x.FilePath)
			.ToListAsync(cancellationToken);
		return [.. records.Select(this._mediaItemTypeService.CreateMediaItemModelFromRecord)];
	}

	/// <summary>
	/// サムネイルに使ったアイテムを記録するためのパス（フォルダグループのフォルダからの相対パス）を求めます。
	/// </summary>
	/// <param name="folderPath">フォルダグループのフォルダのパス。</param>
	/// <param name="itemPath">サムネイルに使ったアイテムのパス。</param>
	/// <returns>フォルダからの相対パス。</returns>
	public static string GetThumbnailItemPath(string folderPath, string itemPath) {
		return Path.GetRelativePath(folderPath, itemPath);
	}

	/// <summary>
	/// 記録したパス（フォルダグループのフォルダからの相対パス）のアイテムを探します。大文字・小文字は区別しません。
	/// </summary>
	/// <param name="items">フォルダ内のアイテム一覧。</param>
	/// <param name="folderPath">フォルダグループのフォルダのパス。</param>
	/// <param name="thumbnailItemPath">記録したアイテムの相対パス。</param>
	/// <returns>見つかったアイテム。ない場合は null。</returns>
	public static IMediaItemViewModel? FindItemByThumbnailItemPath(IEnumerable<IMediaItemViewModel> items, string folderPath, string thumbnailItemPath) {
		ArgumentNullException.ThrowIfNull(items);
		return items.FirstOrDefault(x => IsThumbnailItem(x.FilePath, folderPath, thumbnailItemPath));
	}

	/// <summary>
	/// アイテムが、記録したパス（フォルダグループのフォルダからの相対パス）のものかどうかを判定します。大文字・小文字は区別しません。
	/// </summary>
	/// <param name="itemPath">判定するアイテムのパス。</param>
	/// <param name="folderPath">フォルダグループのフォルダのパス。</param>
	/// <param name="thumbnailItemPath">記録したアイテムの相対パス。</param>
	/// <returns>記録したパスのアイテムの場合は true。</returns>
	public static bool IsThumbnailItem(string itemPath, string folderPath, string thumbnailItemPath) {
		return string.Equals(
			Path.GetFullPath(itemPath),
			Path.GetFullPath(Path.Combine(folderPath, thumbnailItemPath)),
			StringComparison.OrdinalIgnoreCase);
	}

	/// <summary>
	/// モデルからサムネイルのバイナリデータを取得します。
	/// </summary>
	/// <param name="model">メディアアイテムモデル</param>
	/// <returns>サムネイルバイナリデータ。存在しない場合は null。</returns>
	public byte[]? GetThumbnailBinary(IMediaItemModel model) {
		if (model.ThumbnailFilePath == null) {
			return null;
		}
		var path = this._filePathService.GetThumbnailAbsoluteFilePath(model.ThumbnailFilePath);
		return File.Exists(path) ? File.ReadAllBytes(path) : null;
	}

	/// <summary>
	/// モデルから大きいサムネイルのバイナリデータを取得または生成します。
	/// 画像アイテムの場合は元画像から上限サイズで生成し、画像以外の場合は保存済みの大きいサムネイルから取得します。
	/// </summary>
	/// <param name="model">メディアアイテムモデル</param>
	/// <param name="largeMaxSize">大きいサムネイルの長辺上限サイズ</param>
	/// <returns>大きいサムネイルバイナリデータ。利用不可の場合は null。</returns>
	public byte[]? GetLargeThumbnailBinary(IMediaItemModel model, uint largeMaxSize) {
		try {
			if (model.MediaType == MediaType.Image) {
				return File.Exists(model.FilePath)
					? ThumbnailImageUtility.CreateLargeThumbnailFromFile(model.FilePath, largeMaxSize)
					: null;
			}
			if (!string.IsNullOrEmpty(model.LargeThumbnailFilePath) && File.Exists(model.LargeThumbnailFilePath)) {
				return model.LargeThumbnailSize == (int)largeMaxSize
					? File.ReadAllBytes(model.LargeThumbnailFilePath)
					: ThumbnailImageUtility.CreateLargeThumbnailFromFile(model.LargeThumbnailFilePath, largeMaxSize);
			}
		} catch (Exception ex) {
			this._logger.LogError(ex, "Failed to get large thumbnail binary for model {FilePath}", model.FilePath);
		}
		return null;
	}
}