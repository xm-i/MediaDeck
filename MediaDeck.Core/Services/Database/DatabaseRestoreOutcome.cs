namespace MediaDeck.Core.Services.Database;

/// <summary>
/// 起動時に行った復元の結果。
/// </summary>
/// <param name="IsSucceeded">復元できた場合は <c>true</c>。できずに復元前のデータベースのまま起動した場合は <c>false</c>。</param>
/// <param name="BackupCreatedAt">復元したバックアップの作成日時。復元できなかった場合は <c>null</c>。</param>
public sealed record DatabaseRestoreOutcome(bool IsSucceeded, DateTime? BackupCreatedAt);