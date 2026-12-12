namespace MediaDeck.Core.Services.BackgroundWorkers;

/// <summary>
/// <see cref="BackgroundWorker{TItem}"/> の動作オプションです。
/// </summary>
/// <typeparam name="TItem">処理対象項目の型</typeparam>
public sealed class BackgroundWorkerOptions<TItem> where TItem : notnull {
	/// <summary>
	/// 同時に処理する最大件数。既定値は 1（優先度順、同じ優先度の中では投入順に 1 件ずつ処理）です。
	/// 2 以上にすると処理順序は保証されません。
	/// </summary>
	public int MaxConcurrency {
		get;
		init;
	} = 1;

	/// <summary>
	/// 処理待ちの項目と同じ項目が投入された場合に、重複として無視するかどうか。
	/// 処理中（取り出し済み）の項目と同じ項目は、再投入として受け付けます。
	/// </summary>
	public bool DeduplicatePendingItems {
		get;
		init;
	}

	/// <summary>
	/// 重複判定に使用する比較子。未指定の場合は <see cref="EqualityComparer{T}.Default"/> を使用します。
	/// </summary>
	public IEqualityComparer<TItem>? ItemComparer {
		get;
		init;
	}

	/// <summary>
	/// 項目がワーカーから離れるとき（処理完了・失敗・キャンセルによる破棄のいずれか）に 1 回だけ呼ばれるコールバック。
	/// 項目ごとの後始末（進捗の減算など）に使用します。
	/// </summary>
	public Action<TItem>? OnItemFinished {
		get;
		init;
	}

	/// <summary>
	/// 優先度。<see cref="PriorityGate"/> が指定されている場合のみ有効です。
	/// </summary>
	public BackgroundWorkPriority Priority {
		get;
		init;
	} = BackgroundWorkPriority.Normal;

	/// <summary>
	/// 優先度制御に使用する関所。<see langword="null"/> の場合は優先度制御を行いません。
	/// </summary>
	public BackgroundWorkPriorityGate? PriorityGate {
		get;
		init;
	}

	/// <summary>
	/// 未処理の項目が無くなったとき（キャンセル時を除く）に呼ばれるコールバック。
	/// 後続レーンへの投入など、バッチ単位の後処理に使用します。
	/// </summary>
	public Func<CancellationToken, Task>? OnIdleAsync {
		get;
		init;
	}
}