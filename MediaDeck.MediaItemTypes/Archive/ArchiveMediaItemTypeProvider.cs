using System.Collections.Generic;
using System.Threading.Tasks;
using MediaDeck.Common.Utilities;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces.MediaItemTypes;
using MediaDeck.Composition.Interfaces.MediaItemTypes.Models;
using MediaDeck.Composition.Stores.Config.Model;
using MediaDeck.Composition.Tables;
using MediaDeck.MediaItemTypes.Archive.Models;
using MediaDeck.MediaItemTypes.Base;
using Microsoft.Extensions.DependencyInjection;

namespace MediaDeck.MediaItemTypes.Archive;

[Inject(InjectServiceLifetime.Singleton)]
[Inject(InjectServiceLifetime.Singleton, typeof(IMediaItemTypeProvider))]
public class ArchiveMediaItemTypeProvider : BaseMediaItemTypeProvider {

	public ArchiveMediaItemTypeProvider(ConfigModel config) : base(config, MediaType.Archive) {
	}

	/// <summary>
	/// クエリに必要な関連テーブルを含めます。
	/// </summary>
	/// <param name="MediaItems">対象クエリ</param>
	/// <returns>関連テーブルを含めたクエリ</returns>
	public override IQueryable<MediaItem> IncludeTables(IQueryable<MediaItem> MediaItems) {
		return MediaItems
			.Include(mf => mf.ArchiveFile);
	}

	/// <summary>
	/// アーカイブを外部プログラムで開きます。開始位置がエントリ名で指定されている場合は、
	/// アーカイブを開いて画像のエントリの並び（自然順）からページ番号に直し、起動引数の <c>{page}</c> に渡します。
	/// </summary>
	/// <param name="filePath">実行対象のファイルパス</param>
	/// <param name="scopedServiceProvider">実行するタブのスコープを切ったサービスプロバイダー</param>
	/// <param name="program">使う実行プログラム。null の場合は既定のプログラム</param>
	/// <param name="startPosition">開始位置。ない場合は null</param>
	/// <returns>非同期タスク</returns>
	public override async Task ExecuteAsync(string filePath, IServiceProvider scopedServiceProvider, IExecutionProgramObjectModel? program = null, StartPosition? startPosition = null) {
		if (startPosition is { Page: null, Entry: { } entry } position) {
			var mediaItemTypeService = scopedServiceProvider.GetRequiredService<IMediaItemTypeService>();
			var page = await Task.Run(() => ReadEntryPage(filePath, entry, mediaItemTypeService));
			startPosition = position with {
				Page = page
			};
		}
		await base.ExecuteAsync(filePath, scopedServiceProvider, program, startPosition);
	}

	/// <summary>
	/// 画像のエントリの並びから、指定したエントリのページ番号（1 始まり）を求めます。
	/// 見つからない場合（アーカイブの中身が変わった場合など）は 1 ページ目にします。
	/// </summary>
	/// <param name="imageEntries">自然順で並んだ画像のエントリ名の一覧。</param>
	/// <param name="entry">探すエントリ名。</param>
	/// <returns>ページ番号（1 始まり）。</returns>
	public static int FindEntryPage(IReadOnlyList<string> imageEntries, string entry) {
		ArgumentNullException.ThrowIfNull(imageEntries);
		for (var i = 0; i < imageEntries.Count; i++) {
			if (string.Equals(imageEntries[i], entry, StringComparison.Ordinal)) {
				return i + 1;
			}
		}
		return 1;
	}

	/// <summary>
	/// アーカイブを開き、指定したエントリのページ番号（1 始まり）を読み取ります。
	/// アーカイブを読めない場合は 1 ページ目にし、ファイルがない場合のエラーは起動処理に任せます。
	/// </summary>
	/// <param name="filePath">アーカイブのパス。</param>
	/// <param name="entry">探すエントリ名。</param>
	/// <param name="mediaItemTypeService">画像のエントリかどうかを判定するサービス。</param>
	/// <returns>ページ番号（1 始まり）。</returns>
	private static int ReadEntryPage(string filePath, string entry, IMediaItemTypeService mediaItemTypeService) {
		try {
			using var archive = ArchiveFileReader.Open(filePath);
			return FindEntryPage(archive.GetEntryNames(x => mediaItemTypeService.IsTargetPath(x, MediaType.Image)), entry);
		} catch (Exception) {
			// ページが分からなくても開けるよう、1 ページ目から開く
			return 1;
		}
	}
}