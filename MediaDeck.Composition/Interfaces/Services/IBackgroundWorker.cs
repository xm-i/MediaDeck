namespace MediaDeck.Composition.Interfaces.Services;

/// <summary>
/// 型に依存しないバックグラウンドワーカーの共通インターフェースです。
/// 進捗表示やキャンセルなど、ワーカーの種類によらない操作を提供します。
/// </summary>
public interface IBackgroundWorker : IDisposable {
	/// <summary>
	/// ワーカー名（ログ出力用の識別子）
	/// </summary>
	public string Name {
		get;
	}

	/// <summary>
	/// 現在のバッチで処理対象として受け付けた件数
	/// </summary>
	public ReactiveProperty<long> TargetCount {
		get;
	}

	/// <summary>
	/// 現在のバッチで処理が完了した件数（成功・失敗・スキップを含む）
	/// </summary>
	public ReactiveProperty<long> CompletedCount {
		get;
	}

	/// <summary>
	/// 未処理（処理待ち＋処理中）の件数
	/// </summary>
	public int OutstandingCount {
		get;
	}

	/// <summary>
	/// 未処理の項目が無いかどうか
	/// </summary>
	public bool IsIdle {
		get;
	}

	/// <summary>
	/// 処理待ちの項目をすべて破棄し、処理中の項目にキャンセルを通知します。
	/// 件数表示も 0 に戻します。
	/// </summary>
	public void Cancel();

	/// <summary>
	/// アプリ終了に向けてワーカーを停止します。以後の投入は受け付けず、処理待ちの項目を破棄し、処理中の項目にキャンセルを通知します。
	/// </summary>
	/// <returns>処理中の項目が区切りまで終わり、ワーカーが完全に停止すると完了するタスク。待ち時間の上限は呼び出し側で設ける</returns>
	public Task StopAsync();
}