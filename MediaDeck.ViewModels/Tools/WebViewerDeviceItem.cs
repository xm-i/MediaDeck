using System.Windows.Input;

namespace MediaDeck.ViewModels.Tools;

/// <summary>
/// Web ビューアで閲覧した端末の一覧の項目
/// </summary>
/// <param name="Id">端末を区別する ID</param>
/// <param name="Name">端末の名前</param>
/// <param name="Detail">IP アドレスと、最後にアクセスした日時の表示文字列</param>
/// <param name="CanDisconnect">切断できるかどうか</param>
/// <param name="DisconnectCommand">端末を切断するコマンド（<see cref="Id"/> を引数に渡す）</param>
public sealed record WebViewerDeviceItem(Guid Id, string Name, string Detail, bool CanDisconnect, ICommand DisconnectCommand);