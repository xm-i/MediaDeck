namespace MediaDeck.Core.Services.FileChangeMonitor;

/// <summary>
/// 登録済みのファイルの中身がクラウドにしかないかどうかの、DB の記録からの変化です。
/// </summary>
/// <param name="MediaItemId">メディアアイテムID</param>
/// <param name="FilePath">ファイルのパス</param>
/// <param name="IsCloudOnly">今、クラウドにしかないかどうか</param>
public readonly record struct CloudOnlyChange(long MediaItemId, string FilePath, bool IsCloudOnly);