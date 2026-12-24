namespace MediaDeck.Core.Models.Files;

/// <summary>
/// ファイルの移動結果。
/// </summary>
/// <param name="MovedCount">移動した件数。</param>
/// <param name="SkippedCount">同じ名前のファイルやその登録がある、またはすでに移動先にあるため飛ばした件数。</param>
/// <param name="FailedCount">移動に失敗した件数。</param>
public sealed record FileMoveResult(int MovedCount, int SkippedCount, int FailedCount);