namespace MediaDeck.Core.Services.Shutdown;

/// <summary>
/// アプリ終了時に停止を待つ対象です。
/// </summary>
/// <param name="Name">ログに出力する名前</param>
/// <param name="StopAsync">停止を依頼し、停止が終わると完了するタスクを返す処理</param>
public sealed record ShutdownTarget(string Name, Func<Task> StopAsync);