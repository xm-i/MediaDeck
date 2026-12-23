namespace MediaDeck.Core.Services.Database;

/// <summary>
/// データベースの構造を更新する前に作られたバックアップファイル。
/// </summary>
/// <param name="FilePath">バックアップファイルのフルパス。</param>
/// <param name="DatabaseVersion">バックアップしたデータベースのバージョン（更新前のバージョン）。</param>
/// <param name="CreatedAt">作成日時（現地時刻）。</param>
/// <param name="FileSize">ファイルサイズ（バイト）。</param>
public sealed record DatabaseBackupFile(string FilePath, int DatabaseVersion, DateTime CreatedAt, long FileSize);