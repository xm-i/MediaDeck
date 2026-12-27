using System.Globalization;
using System.Text.RegularExpressions;
using MediaDeck.Common.Utilities;
using MediaDeck.Composition.Database;

namespace MediaDeck.Core.Services.Database;

/// <summary>
/// データベースと同じフォルダに置くバックアップファイルの、名前の付け方と書き出しをまとめたユーティリティ。
/// </summary>
internal static partial class DatabaseBackupStorage {
	/// <summary>
	/// ファイル名に含める日時の書式。
	/// </summary>
	private const string TimestampFormat = "yyyyMMdd-HHmmss";

	/// <summary>
	/// 手動で作ったバックアップの名前に付ける語。
	/// </summary>
	private const string ManualMarker = "manual";

	/// <summary>
	/// 復元前に残したバックアップの名前に付ける語。
	/// </summary>
	private const string BeforeRestoreMarker = "restore";

	/// <summary>
	/// バックアップを探すときの、データベースのファイル名に続く部分の検索パターン。
	/// </summary>
	public const string SearchSuffix = ".bak-v*";

	/// <summary>
	/// バックアップのファイルパスを生成します。既存ファイルと重複する場合は連番を付与します。
	/// </summary>
	/// <param name="databaseFilePath">バックアップ対象の DB ファイルパス。</param>
	/// <param name="kind">作るきっかけ。</param>
	/// <param name="databaseVersion">バックアップする DB のバージョン。</param>
	/// <param name="timestamp">ファイル名に含める日時。</param>
	/// <returns>まだ存在しないバックアップファイルのフルパス。</returns>
	public static string CreateFilePath(string databaseFilePath, DatabaseBackupKind kind, int databaseVersion, DateTime timestamp) {
		var marker = kind switch {
			DatabaseBackupKind.Manual => $"-{ManualMarker}",
			DatabaseBackupKind.BeforeRestore => $"-{BeforeRestoreMarker}",
			_ => string.Empty
		};
		var time = timestamp.ToString(TimestampFormat, CultureInfo.InvariantCulture);
		return AvoidExistingFile(string.Create(CultureInfo.InvariantCulture, $"{Path.GetFullPath(databaseFilePath)}.bak-v{databaseVersion}-{time}{marker}"));
	}

	/// <summary>
	/// 壊れていて読み取れないデータベースを残すときの、ファイルパスを生成します。既存ファイルと重複する場合は連番を付与します。
	/// 復元できないため、バックアップの一覧に出ない名前にします。
	/// </summary>
	/// <param name="databaseFilePath">壊れた DB のファイルパス。</param>
	/// <param name="timestamp">ファイル名に含める日時。</param>
	/// <returns>まだ存在しないファイルのフルパス。</returns>
	public static string CreateCorruptedFilePath(string databaseFilePath, DateTime timestamp) {
		var time = timestamp.ToString(TimestampFormat, CultureInfo.InvariantCulture);
		return AvoidExistingFile($"{Path.GetFullPath(databaseFilePath)}.corrupted-{time}");
	}

	/// <summary>
	/// 同じ名前のファイルがすでにある場合に、連番を付けた名前にします。
	/// </summary>
	/// <param name="basePath">付けたい名前のフルパス。</param>
	/// <returns>まだ存在しないファイルのフルパス。</returns>
	private static string AvoidExistingFile(string basePath) {
		var candidate = basePath;
		for (var i = 1; File.Exists(candidate); i++) {
			candidate = $"{basePath}-{i}";
		}
		return candidate;
	}

	/// <summary>
	/// ファイルの名前がバックアップの形式に合う場合に、名前から分かる情報を読み取ります。
	/// </summary>
	/// <param name="databaseFileName">データベースのファイル名。</param>
	/// <param name="file">調べるファイル。</param>
	/// <returns>バックアップの情報。名前の形式に合わない場合は <c>null</c>。</returns>
	public static DatabaseBackupFile? TryParse(string databaseFileName, FileInfo file) {
		if (!file.Name.StartsWith(databaseFileName, StringComparison.OrdinalIgnoreCase)) {
			return null;
		}
		var match = SuffixRegex().Match(file.Name[databaseFileName.Length..]);
		if (!int.TryParse(match.Groups["version"].Value, NumberStyles.None, CultureInfo.InvariantCulture, out var version)
			|| !DateTime.TryParseExact(match.Groups["time"].Value, TimestampFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var createdAt)) {
			return null;
		}
		var kind = match.Groups["kind"].Value switch {
			ManualMarker => DatabaseBackupKind.Manual,
			BeforeRestoreMarker => DatabaseBackupKind.BeforeRestore,
			_ => DatabaseBackupKind.BeforeUpdate
		};
		return new DatabaseBackupFile(file.FullName, kind, version, createdAt, file.Length);
	}

	/// <summary>
	/// 使用中の DB のバックアップを、同じフォルダに書き出します。
	/// 接続中でも整合性のとれたコピーを得るため、ファイルコピーではなく SQLite の <c>VACUUM INTO</c> を使用します。
	/// 書きかけのファイルがバックアップとして一覧に出ないよう、別名で書き終えてから正式な名前にします。
	/// </summary>
	/// <param name="db">データベースコンテキスト。</param>
	/// <param name="databaseFilePath">バックアップ対象の DB ファイルパス。</param>
	/// <param name="kind">作るきっかけ。</param>
	/// <param name="databaseVersion">バックアップする DB のバージョン。</param>
	/// <param name="cancellationToken">キャンセルトークン。</param>
	/// <returns>作成したバックアップファイルのフルパス。</returns>
	public static async Task<string> WriteAsync(MediaDeckDbContext db, string databaseFilePath, DatabaseBackupKind kind, int databaseVersion, CancellationToken cancellationToken) {
		var temporaryPath = GetTemporaryFilePath(databaseFilePath);
		// 前回の途中でアプリが終了していると残っている。VACUUM INTO は既存のファイルには書き込めない
		File.Delete(temporaryPath);
		try {
			await db.Database.ExecuteSqlRawAsync("VACUUM INTO {0}", [temporaryPath], cancellationToken).ConfigureAwait(false);
			var backupPath = CreateFilePath(databaseFilePath, kind, databaseVersion, DateTime.Now);
			await SafeFileUtility.MoveWithRetryAsync(temporaryPath, backupPath, cancellationToken: cancellationToken).ConfigureAwait(false);
			return backupPath;
		} catch {
			TryDelete(temporaryPath);
			throw;
		}
	}

	/// <summary>
	/// 書き出し中のバックアップに使う、一時ファイルのパスを取得します。
	/// </summary>
	/// <param name="databaseFilePath">バックアップ対象の DB ファイルパス。</param>
	/// <returns>一時ファイルのフルパス。</returns>
	public static string GetTemporaryFilePath(string databaseFilePath) {
		return $"{Path.GetFullPath(databaseFilePath)}.backup.tmp";
	}

	/// <summary>
	/// 一時ファイルを削除します。使用中などで削除できなくても、バックアップや復元の結果には影響しないため例外は送出しません。
	/// </summary>
	/// <param name="path">削除するファイルのパス。</param>
	public static void TryDelete(string path) {
		try {
			File.Delete(path);
		} catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) {
			// 次に同じ名前の一時ファイルを使う前にも削除する
		}
	}

	/// <summary>
	/// <see cref="CreateFilePath"/> が付ける名前の形式（<c>.bak-v版-日時</c>。きっかけを表す語と、同名があるときの連番が続くことがある）。
	/// </summary>
	[GeneratedRegex(@"\A\.bak-v(?<version>[0-9]+)-(?<time>[0-9]{8}-[0-9]{6})(?:-(?<kind>manual|restore))?(?:-[0-9]+)?\z", RegexOptions.CultureInvariant)]
	private static partial Regex SuffixRegex();
}