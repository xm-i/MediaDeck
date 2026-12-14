using MediaDeck.Common.Utilities;
using Microsoft.Extensions.Logging;

namespace MediaDeck.Core.Services;

/// <summary>
/// Windows のシェルを使ってファイルをごみ箱へ移動する <see cref="IRecycleBinService"/> の実装。
/// </summary>
/// <param name="logger">ロガー。</param>
[Inject(InjectServiceLifetime.Singleton, typeof(IRecycleBinService))]
public class RecycleBinService(ILogger<RecycleBinService> logger) : IRecycleBinService {
	private readonly ILogger<RecycleBinService> _logger = logger;

	/// <inheritdoc />
	public IReadOnlyList<string> MoveToRecycleBin(IReadOnlyList<string> paths) {
		ArgumentNullException.ThrowIfNull(paths);
		if (paths.Count == 0) {
			return [];
		}

		var result = RecycleBinUtility.MoveToRecycleBin(paths);
		if (result != 0) {
			// 一部だけ移動できた場合もあるため、成否は下でパスごとに確かめる
			this._logger.LogWarning("ごみ箱への移動でシェルがエラーを返しました。Result={Result}, Count={Count}", result, paths.Count);
		}
		return paths.Where(x => !File.Exists(x)).ToArray();
	}
}