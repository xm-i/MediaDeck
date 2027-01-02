namespace MediaDeck.MediaItemTypes.Base.Models;

/// <summary>
/// 外部プログラムの追加・編集ダイアログで選ぶ、開くアプリの決め方 1 つ分。
/// </summary>
/// <param name="UsesWindowsDefaultApp">実行ファイルを指定せず、Windows の既定のアプリで開くかどうか。</param>
/// <param name="DisplayName">表示名。</param>
/// <param name="Description">どのアプリで開くかの説明。</param>
public sealed record ExecutionTargetOption(bool UsesWindowsDefaultApp, string DisplayName, string Description);