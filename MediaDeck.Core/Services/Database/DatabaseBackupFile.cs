namespace MediaDeck.Core.Services.Database;

/// <summary>
/// データベースのバックアップファイル。
/// </summary>
/// <param name="FilePath">バックアップファイルのフルパス。</param>
/// <param name="Kind">作られたきっかけ。</param>
/// <param name="DatabaseVersion">バックアップしたデータベースのバージョン。</param>
/// <param name="CreatedAt">作成日時（現地時刻）。</param>
/// <param name="FileSize">ファイルサイズ（バイト）。</param>
public sealed record DatabaseBackupFile(string FilePath, DatabaseBackupKind Kind, int DatabaseVersion, DateTime CreatedAt, long FileSize);