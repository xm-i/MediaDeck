using System.IO;
using System.Threading.Tasks;
using MediaDeck.Common.Extensions;
using MediaDeck.Common.Utilities;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces.MediaItemTypes;
using MediaDeck.Composition.Interfaces.MediaItemTypes.Models;
using MediaDeck.Composition.Interfaces.Notifications;
using MediaDeck.Composition.Stores.Config.Model;
using MediaDeck.Composition.Tables;
using MediaDeck.MediaItemTypes.Base;
using Microsoft.Extensions.DependencyInjection;

namespace MediaDeck.MediaItemTypes.FolderGroup;

[Inject(InjectServiceLifetime.Singleton)]
[Inject(InjectServiceLifetime.Singleton, typeof(IMediaItemTypeProvider))]
public class FolderGroupMediaItemTypeProvider : BaseMediaItemTypeProvider {
	private readonly IServiceProvider _serviceProvider;

	public FolderGroupMediaItemTypeProvider(ConfigModel config, IServiceProvider serviceProvider) : base(config, MediaType.FolderGroup) {
		this._serviceProvider = serviceProvider;
	}

	public override bool IsTargetPath(string path) {
		return Directory.Exists(path);
	}

	public override MediaItemPathStatus GetPathStatus(string path) {
		var directoryInfo = new DirectoryInfo(path);
		if (!directoryInfo.Exists) {
			return new(false, 0, DateTime.MinValue, DateTime.MinValue, DateTime.MinValue);
		}

		return new(true, 0, directoryInfo.CreationTime, directoryInfo.LastWriteTime, directoryInfo.LastAccessTime);
	}


	/// <summary>
	/// フォルダーには再生位置やページがないため、開始位置は渡せません。
	/// </summary>
	/// <param name="program">実行プログラム設定</param>
	/// <returns>常に <c>false</c>。</returns>
	public override bool CanPassStartPosition(IExecutionProgramObjectModel program) {
		return false;
	}

	/// <summary>
	/// フォルダーは内部ビューアではなく、一覧に中身を表示します。
	/// </summary>
	/// <param name="program">使う実行プログラム。null の場合は既定のプログラム</param>
	/// <returns>常に <c>false</c>。</returns>
	public override bool OpensInViewer(IExecutionProgramObjectModel? program = null) {
		return false;
	}

	/// <inheritdoc />
	public override bool OpensInApp(IExecutionProgramObjectModel? program = null) {
		return this.IsInternalProgram(program);
	}

	/// <summary>
	/// フォルダグループの実行処理。
	/// 設定に応じて外部プログラムを起動するか、MediaDeck内でそのフォルダを開く。
	/// </summary>
	/// <param name="filePath">実行ファイルパス</param>
	/// <param name="scopedServiceProvider">実行するタブのスコープを切ったサービスプロバイダー</param>
	/// <param name="program">使う実行プログラム。null の場合は既定のプログラム</param>
	/// <param name="startPosition">開始位置。外部プログラムで開く場合は基底実装へ引き継ぐ（フォルダーでは通常 null）</param>
	public override Task ExecuteAsync(string filePath, IServiceProvider scopedServiceProvider, IExecutionProgramObjectModel? program = null, StartPosition? startPosition = null) {
		program ??= this._config.ExecutionConfig.GetDefaultProgram(this.MediaType);
		// 実行方法が Internal の場合（設定がない場合を含む）
		if (this.OpensInApp(program)) {
			// 現在のフォルダ条件を削除し、対象のパスを検索トークンとして追加する
			var searchDispatcher = scopedServiceProvider.GetRequiredService<ISearchConditionNotificationDispatcher>();
			searchDispatcher.UpdateRequest.OnNext(conditions => {
				conditions.RemoveRange(conditions.Where(x => x is IRepositorySearchCondition));

				// IFolderSearchCondition をサービスプロバイダーから取得して設定する
				var folderCondition = this._serviceProvider.GetRequiredService<IFolderSearchCondition>();
				folderCondition.FolderPath = filePath;
				folderCondition.IncludeSubDirectories = true;

				conditions.Add(folderCondition);
			});
			return Task.CompletedTask;
		}

		// それ以外（External）はベースクラスのロジック（外部起動）を使用
		return base.ExecuteAsync(filePath, scopedServiceProvider, program, startPosition);
	}

	public override IQueryable<MediaItem> IncludeTables(IQueryable<MediaItem> MediaItems) {
		return MediaItems
			.Include(mf => mf.FolderGroupFile);
	}
}