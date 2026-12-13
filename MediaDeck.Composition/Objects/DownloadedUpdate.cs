namespace MediaDeck.Composition.Objects;

/// <summary>
/// ダウンロード済みの更新パッケージを表すハンドル。
/// 中身はインストーラーの実装ごとに異なり、ダウンロードしたものと同じ更新を適用するために、適用時にそのまま渡す。
/// </summary>
public abstract class DownloadedUpdate {
}