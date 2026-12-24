using MediaDeck.Common.Base;

namespace MediaDeck.Core.Services.ThumbnailRegeneration;

/// <summary>
/// 登録済みのメディアアイテムのサムネイルを、バックグラウンドで作り直すサービスのインターフェースです。
/// </summary>
public interface IThumbnailRegenerationService : IServiceBase {
	/// <summary>
	/// サムネイルを作り直すワーカー。件数表示・全体のキャンセル・停止に使用します。
	/// </summary>
	public IBackgroundWorker Worker {
		get;
	}

	/// <summary>
	/// 処理中または順番待ちのまとまりがあるかどうか。
	/// </summary>
	public bool HasActiveBatch {
		get;
	}

	/// <summary>
	/// 進み具合の画面で開くまとまり。処理中のものがあればそのまとまり、なければ最後に終わったまとまりです。
	/// 起動してから一度も実行していない場合は <see langword="null"/>。変更は任意のスレッドで通知します。
	/// </summary>
	public ReadOnlyReactiveProperty<ThumbnailRegenerationBatch?> CurrentBatch {
		get;
	}

	/// <summary>
	/// まとまりをキューの最後に追加します。先に追加したまとまりの処理は中断しません。
	/// アプリの終了処理中で受け付けられない場合は、キャンセルされたものとしてすぐに終わらせます。
	/// </summary>
	/// <param name="batch">追加するまとまり。破棄はこのサービスが行います。</param>
	public void Enqueue(ThumbnailRegenerationBatch batch);

	/// <summary>
	/// まとまりをキャンセルします。作り直し済みのサムネイルは元に戻しません。ほかのまとまりの処理は続けます。
	/// </summary>
	/// <param name="batch">キャンセルするまとまり。</param>
	public void Cancel(ThumbnailRegenerationBatch batch);
}