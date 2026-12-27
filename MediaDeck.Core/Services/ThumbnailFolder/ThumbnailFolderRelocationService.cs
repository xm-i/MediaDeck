using MediaDeck.Common.Base;
using MediaDeck.Composition.Stores.Config.Model;
using Microsoft.Extensions.Logging;

namespace MediaDeck.Core.Services.ThumbnailFolder;

/// <summary>
/// データの保存先が変わったときに、どちらの保存先のサムネイルを使うかを決めるサービス。
/// </summary>
/// <remarks>
/// サムネイルを読み書きする処理が動き出す前（起動処理の最初）に、1 回だけ使います。
/// </remarks>
[Inject(InjectServiceLifetime.Singleton)]
public class ThumbnailFolderRelocationService : ServiceBase {
	private readonly PathConfigModel _pathConfig;
	private readonly IAppPathProvider _appPathProvider;
	private readonly ILogger<ThumbnailFolderRelocationService> _logger;

	/// <summary>
	/// <see cref="ThumbnailFolderRelocationService"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="pathConfig">パスの設定。</param>
	/// <param name="appPathProvider">今のデータの保存先を取得するためのパスプロバイダー。</param>
	/// <param name="logger">ロガー。</param>
	public ThumbnailFolderRelocationService(PathConfigModel pathConfig, IAppPathProvider appPathProvider, ILogger<ThumbnailFolderRelocationService> logger) {
		this._pathConfig = pathConfig;
		this._appPathProvider = appPathProvider;
		this._logger = logger;
	}

	/// <summary>
	/// 今回の起動で、利用者に確認せずに今の保存先に合わせた場合に、その内容を取得します。それ以外の場合は <c>null</c>。
	/// </summary>
	public ThumbnailFolderRelocation? AutomaticRelocation {
		get;
		private set;
	}

	/// <summary>
	/// サムネイルのフォルダが前の保存先を指したままになっている場合に、使う場所を決めて設定に反映します。
	/// 前の保存先のサムネイルが残っている場合だけ、利用者に確認します。
	/// </summary>
	/// <param name="confirmAsync">
	/// 利用者に確認する処理。前の保存先のサムネイルを使い続ける場合は <c>true</c>、今の保存先を使う場合は <c>false</c>、
	/// 確認できなかった場合は <c>null</c> を返します（次の起動でもう一度確認します）。
	/// </param>
	/// <returns>処理の完了を表すタスク。</returns>
	public async Task ResolveAsync(Func<ThumbnailFolderRelocation, Task<bool?>> confirmAsync) {
		ArgumentNullException.ThrowIfNull(confirmAsync);
		var baseDirectory = this._appPathProvider.BaseDirectory;
		if (this._pathConfig.KeepsPreviousThumbnails.Value && this._pathConfig.IsDefaultThumbnailFolder(baseDirectory)) {
			// 使い続けていた前の保存先に戻った（ドライブ文字が元に戻ったなど）ため、一時ファイルのフォルダも合わせる
			this._pathConfig.FollowBaseDirectory(baseDirectory);
			return;
		}
		// ネットワーク上のフォルダーなどでは応答に時間がかかるため、UI スレッドでは調べない
		if (await Task.Run(() => this.Detect(baseDirectory)) is not { } relocation) {
			return;
		}
		this._logger.LogInformation("データの保存先が変わっています: {Relocation}", relocation);

		bool? keepsPrevious;
		if (this._pathConfig.KeepsPreviousThumbnails.Value) {
			// 使い続けることを選んだ場所が見つかる間は、保存先がまた変わっても確認しない
			keepsPrevious = relocation.HasPreviousThumbnails ? true : await confirmAsync(relocation);
		} else if (relocation.HasPreviousThumbnails) {
			keepsPrevious = await confirmAsync(relocation);
		} else {
			keepsPrevious = false;
			this.AutomaticRelocation = relocation;
		}

		if (keepsPrevious is not { } keeps) {
			this._logger.LogWarning("サムネイルの場所を確認できなかったため、次の起動でもう一度確認します。");
			return;
		}
		if (keeps) {
			this._pathConfig.KeepPreviousThumbnails(baseDirectory);
		} else {
			this._pathConfig.FollowBaseDirectory(baseDirectory);
		}
		this._logger.LogInformation("サムネイルのフォルダ: {ThumbnailFolder}", this._pathConfig.ThumbnailFolderPath.Value);
	}

	/// <summary>
	/// サムネイルのフォルダが前の保存先を指したままになっているかどうかと、それぞれの場所にサムネイルがあるかどうかを調べます。
	/// </summary>
	/// <param name="baseDirectory">今のデータの保存先。</param>
	/// <returns>調べた結果。前の保存先を指していない場合は <c>null</c>。</returns>
	private ThumbnailFolderRelocation? Detect(string baseDirectory) {
		if (this._pathConfig.GetPreviousBaseDirectory(baseDirectory) is null) {
			return null;
		}
		var previousFolder = this._pathConfig.ThumbnailFolderPath.Value;
		var currentFolder = PathConfigModel.GetDefaultThumbnailFolderPath(baseDirectory);
		return new(previousFolder, currentFolder, this.HasContents(previousFolder), this.HasContents(currentFolder));
	}

	/// <summary>
	/// フォルダがあり、中に何か入っているかどうかを調べます。
	/// </summary>
	/// <param name="folder">フォルダのパス。</param>
	/// <returns>中に何か入っている場合は <c>true</c>。読み取れない場合は、使えないため <c>false</c>。</returns>
	private bool HasContents(string folder) {
		try {
			return Directory.Exists(folder) && Directory.EnumerateFileSystemEntries(folder).Any();
		} catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) {
			this._logger.LogWarning(ex, "サムネイルのフォルダを調べられませんでした: {Folder}", folder);
			return false;
		}
	}
}