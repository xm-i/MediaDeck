using System.IO;
using System.Threading.Tasks;

using MediaDeck.Common.Utilities;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces.MediaItemTypes;
using MediaDeck.Composition.Interfaces.MediaItemTypes.Models;
using MediaDeck.Composition.Stores.Config.Model;
using MediaDeck.Composition.Tables;

namespace MediaDeck.MediaItemTypes.Base;

public abstract class BaseMediaItemTypeProvider : IMediaItemTypeProvider {
	protected readonly ConfigModel _config;

	public BaseMediaItemTypeProvider(ConfigModel config, MediaType mediaType) {
		this._config = config;
		this.MediaType = mediaType;
	}

	public MediaType MediaType {
		get;
	}

	public abstract IQueryable<MediaItem> IncludeTables(IQueryable<MediaItem> MediaItems);

	public virtual bool IsTargetPath(string path) {
		var extension = Path.GetExtension(path);
		if (string.IsNullOrWhiteSpace(extension)) {
			return false;
		}

		return this._config.ScanConfig.TargetExtensions
			.Any(x =>
				x.MediaType.Value == this.MediaType &&
				string.Equals(x.Extension.Value, extension, StringComparison.OrdinalIgnoreCase));
	}

	public virtual MediaItemPathStatus GetPathStatus(string path) {
		var fileInfo = new FileInfo(path);
		if (!fileInfo.Exists) {
			return new(false, 0, DateTime.MinValue, DateTime.MinValue, DateTime.MinValue);
		}

		return new(true, fileInfo.Length, fileInfo.CreationTime, fileInfo.LastWriteTime, fileInfo.LastAccessTime, CloudOnlyFileUtility.IsCloudOnly(fileInfo.Attributes));
	}

	/// <summary>
	/// 指定されたファイルパスに対してこのメディアタイプ固有の実行処理を行う。
	/// デフォルト実装では、ExecutionConfig の外部プログラム設定に従って実行する。
	/// 各メディアタイプで独自の実行ロジックが必要な場合はオーバーライドする。
	/// </summary>
	/// <param name="filePath">実行対象のファイルパス</param>
	/// <param name="scopedServiceProvider">実行するタブのスコープを切ったサービスプロバイダー</param>
	/// <param name="program">使う実行プログラム。null の場合は既定のプログラム</param>
	/// <param name="startPosition">開始位置（動画の再生位置、PDF・アーカイブのページ）。指定した場合は「位置を指定して開くときの引数」を使う。関連付けで開く場合は渡せないため使わない</param>
	/// <returns>非同期タスク</returns>
	/// <exception cref="FileNotFoundException">実行対象のファイル（またはフォルダー）が存在しない場合。</exception>
	/// <exception cref="Composition.Exceptions.MissingPathPlaceholderException">使う起動引数が設定されているのに <c>{path}</c> を含まない場合。</exception>
	public virtual Task ExecuteAsync(string filePath, IServiceProvider scopedServiceProvider, IExecutionProgramObjectModel? program = null, StartPosition? startPosition = null) {
		EnsureTargetExists(filePath);
		program ??= this._config.ExecutionConfig.GetDefaultProgram(this.MediaType);

		// 「Windows の既定のアプリ」の設定（パスが空）と、内部ビューアのない画面で開く「MediaDeck 内で開く」設定は、関連付けで開く
		if (program is not Models.DefaultExecutionProgramObjectModel { IsInternal: false, HasPath: true } defaultProgram) {
			ShellUtility.ShellExecute(filePath);
		} else {
			var arguments = defaultProgram.BuildArguments(filePath, startPosition);
			ShellUtility.ShellExecute(defaultProgram.Path.Value, arguments);
		}
		return Task.CompletedTask;
	}

	/// <summary>
	/// 指定した実行プログラムに開始位置（動画の再生位置、PDF・アーカイブのページ）を渡せるかどうかを判定します。
	/// 起動するプログラムが指定されていて、「位置を指定して開くときの引数」が設定されている場合だけ渡せます。
	/// 関連付けで開く場合は開始位置を渡す手段がありません。
	/// </summary>
	/// <param name="program">実行プログラム設定</param>
	/// <returns>開始位置を渡せる場合は <c>true</c>。</returns>
	public virtual bool CanPassStartPosition(IExecutionProgramObjectModel program) {
		return program is Models.DefaultExecutionProgramObjectModel { IsInternal: false, HasPath: true, HasPositionArgs: true };
	}

	/// <summary>
	/// 内部ビューアで開くかどうかを判定します。プレビューを表示できない種別（不明なファイル）は、内部ビューアでは開きません。
	/// </summary>
	/// <param name="program">使う実行プログラム。null の場合は既定のプログラム</param>
	/// <returns>内部ビューアで開く場合は <c>true</c>。</returns>
	public virtual bool OpensInViewer(IExecutionProgramObjectModel? program = null) {
		return this.MediaType != MediaType.Unknown && this.IsInternalProgram(program);
	}

	/// <inheritdoc />
	public virtual bool OpensInApp(IExecutionProgramObjectModel? program = null) {
		return false;
	}

	/// <summary>
	/// 実行方法が「MediaDeck 内で開く」かどうかを判定します。実行プログラムを 1 件も登録していない場合も、MediaDeck 内で開きます。
	/// </summary>
	/// <param name="program">使う実行プログラム。null の場合は既定のプログラム</param>
	/// <returns>MediaDeck 内で開く場合は <c>true</c>。</returns>
	protected bool IsInternalProgram(IExecutionProgramObjectModel? program) {
		return (program ?? this._config.ExecutionConfig.GetDefaultProgram(this.MediaType)) is null or Models.DefaultExecutionProgramObjectModel { IsInternal: true };
	}

	/// <summary>
	/// 実行対象のファイルまたはフォルダーが存在することを確認します。
	/// 存在しないパスをシェルに渡すと、外部プログラム側で分かりにくいエラーになるため、事前に検出します。
	/// </summary>
	/// <param name="path">実行対象のパス。</param>
	/// <exception cref="FileNotFoundException">パスが存在しない場合。</exception>
	protected static void EnsureTargetExists(string path) {
		if (!File.Exists(path) && !Directory.Exists(path)) {
			// 例外のメッセージは開発者向け（ログ用）のため英語にする。画面には呼び出し側がリソースの文言を出す
			throw new FileNotFoundException("The file to execute was not found.", path);
		}
	}
}