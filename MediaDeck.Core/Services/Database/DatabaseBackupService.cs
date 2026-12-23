using System.Globalization;
using System.Text.RegularExpressions;
using MediaDeck.Common.Base;

namespace MediaDeck.Core.Services.Database;

/// <summary>
/// データベースの構造を更新する前に <see cref="DatabaseMigrationService"/> が作ったバックアップの一覧取得と削除を行うサービス。
/// </summary>
/// <param name="appPathProvider">データベースの場所を取得するためのパスプロバイダー。</param>
/// <param name="recycleBinService">ごみ箱への移動サービス。</param>
[Inject(InjectServiceLifetime.Singleton)]
public partial class DatabaseBackupService(IAppPathProvider appPathProvider, IRecycleBinService recycleBinService) : ServiceBase {
	private readonly IAppPathProvider _appPathProvider = appPathProvider;
	private readonly IRecycleBinService _recycleBinService = recycleBinService;

	/// <summary>
	/// バックアップの一覧を、新しいものから順に取得します。
	/// データベースと同じフォルダにあるファイルのうち、バックアップの名前の形式に合うものだけを対象にします。
	/// </summary>
	/// <returns>バックアップの一覧。</returns>
	public IReadOnlyList<DatabaseBackupFile> GetBackups() {
		var databaseFile = new FileInfo(this._appPathProvider.DatabaseFilePath);
		if (databaseFile.Directory is not { Exists: true } directory) {
			return [];
		}

		var backups = new List<DatabaseBackupFile>();
		foreach (var file in directory.EnumerateFiles($"{databaseFile.Name}.bak-v*")) {
			if (TryParseSuffix(file.Name[databaseFile.Name.Length..], out var version, out var createdAt)) {
				backups.Add(new DatabaseBackupFile(file.FullName, version, createdAt, file.Length));
			}
		}
		return [.. backups
			.OrderByDescending(x => x.CreatedAt)
			.ThenByDescending(x => x.FilePath, StringComparer.Ordinal)];
	}

	/// <summary>
	/// バックアップをごみ箱へ移動します。
	/// シェルの警告ダイアログ（ごみ箱へ送れない場所の完全削除の確認）を正しく出すため、UI スレッドで呼び出してください。
	/// </summary>
	/// <param name="backup">対象のバックアップ。</param>
	/// <returns>元の場所から無くなった場合は <c>true</c>。使用中などで残っている場合は <c>false</c>。</returns>
	public bool MoveToRecycleBin(DatabaseBackupFile backup) {
		ArgumentNullException.ThrowIfNull(backup);
		return this._recycleBinService.MoveToRecycleBin([backup.FilePath]).Count > 0;
	}

	/// <summary>
	/// ファイル名のうちデータベースのファイル名に続く部分から、バージョンと作成日時を読み取ります。
	/// </summary>
	/// <param name="suffix">データベースのファイル名に続く部分。</param>
	/// <param name="version">データベースのバージョン。</param>
	/// <param name="createdAt">作成日時。</param>
	/// <returns>バックアップの名前の形式に合う場合は <c>true</c>。</returns>
	private static bool TryParseSuffix(string suffix, out int version, out DateTime createdAt) {
		var match = BackupSuffixRegex().Match(suffix);
		createdAt = default;
		return int.TryParse(match.Groups["version"].Value, NumberStyles.None, CultureInfo.InvariantCulture, out version)
			&& DateTime.TryParseExact(match.Groups["time"].Value, "yyyyMMdd-HHmmss", CultureInfo.InvariantCulture, DateTimeStyles.None, out createdAt);
	}

	/// <summary>
	/// <see cref="DatabaseMigrationService.CreateBackupFilePath"/> が付ける名前の形式（<c>.bak-v版-日時</c>。同名があれば末尾に連番）。
	/// </summary>
	[GeneratedRegex(@"\A\.bak-v(?<version>[0-9]+)-(?<time>[0-9]{8}-[0-9]{6})(?:-[0-9]+)?\z", RegexOptions.CultureInvariant)]
	private static partial Regex BackupSuffixRegex();
}