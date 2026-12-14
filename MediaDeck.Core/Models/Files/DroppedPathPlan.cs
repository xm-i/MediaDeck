namespace MediaDeck.Core.Models.Files;

/// <summary>
/// ドロップされたパスの分け方。
/// </summary>
/// <param name="InsideRegisteredFolders">登録済みフォルダの中にあるファイル・フォルダのパス。</param>
/// <param name="FoldersToAdd">登録済みフォルダの外にあり、ライブラリへの追加が必要なフォルダのパス（ファイルはその親フォルダ）。</param>
public sealed record DroppedPathPlan(IReadOnlyList<string> InsideRegisteredFolders, IReadOnlyList<string> FoldersToAdd);