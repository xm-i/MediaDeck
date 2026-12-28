namespace MediaDeck.Core.Models.FolderManager;

/// <summary>
/// 除外するフォルダーを追加した結果。
/// </summary>
/// <param name="AddedCount">追加した件数。すでに除外されていたものは含まない</param>
/// <param name="NotSubfolders">登録フォルダーの中にないため、追加しなかったフォルダーのパス</param>
public sealed record AddExcludedFoldersResult(int AddedCount, IReadOnlyList<string> NotSubfolders);