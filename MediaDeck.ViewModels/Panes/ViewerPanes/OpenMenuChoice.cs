using MediaDeck.Composition.Interfaces.MediaItemTypes.Models;

namespace MediaDeck.ViewModels.Panes.ViewerPanes;

/// <summary>
/// 右クリックメニューで選べる、ファイルの開き方 1 つ分。
/// </summary>
/// <param name="Program">実行プログラム設定。登録がなくても選べる、MediaDeck の中で開く方法では <c>null</c>。</param>
/// <param name="IsInMediaDeck">外部のアプリではなく、MediaDeck の中で開くかどうか。</param>
/// <param name="IsDefault">ダブルクリックで開くときに使う、既定の開き方かどうか。</param>
public sealed record OpenMenuChoice(IExecutionProgramObjectModel? Program, bool IsInMediaDeck, bool IsDefault);