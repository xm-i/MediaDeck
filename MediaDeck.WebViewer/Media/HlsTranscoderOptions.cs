namespace MediaDeck.WebViewer.Media;

/// <summary>
/// 変換しながら再生する仕組み（<see cref="HlsTranscoder"/>）の上限と待ち時間の設定
/// </summary>
internal sealed record HlsTranscoderOptions {
	/// <summary>
	/// 既定の設定
	/// </summary>
	public static HlsTranscoderOptions Default {
		get;
	} = new();

	/// <summary>
	/// 同時に変換する動画の数の上限。超える場合は、最も長く要求のない動画の変換を止める
	/// </summary>
	public int MaxRunningJobs {
		get;
		init;
	} = 2;

	/// <summary>
	/// 変換中の位置からこのセグメント数より先が要求された場合は、待たずにその位置から変換をやり直す（シークへの対応）
	/// </summary>
	public int RestartDistance {
		get;
		init;
	} = 3;

	/// <summary>
	/// 最後に要求されたセグメントよりこの数以上先まで変換が進んだら、変換を止める（ディスクの使用量と PC の負荷を抑える）
	/// </summary>
	public int MaxSegmentsAhead {
		get;
		init;
	} = 30;

	/// <summary>
	/// 最後に要求されたセグメントよりこの数以上前のセグメントは削除する
	/// </summary>
	public int KeepSegmentsBehind {
		get;
		init;
	} = 10;

	/// <summary>
	/// 要求がないままこの時間が過ぎたら、変換を止める
	/// </summary>
	public TimeSpan IdleTimeout {
		get;
		init;
	} = TimeSpan.FromSeconds(60);

	/// <summary>
	/// 要求がないままこの時間が過ぎたら、その動画のセグメントをすべて削除する
	/// </summary>
	public TimeSpan ItemRetention {
		get;
		init;
	} = TimeSpan.FromMinutes(10);

	/// <summary>
	/// 1 つのセグメントの変換を待つ時間の上限
	/// </summary>
	public TimeSpan SegmentTimeout {
		get;
		init;
	} = TimeSpan.FromSeconds(60);

	/// <summary>
	/// セグメントの書き出しを確認する間隔
	/// </summary>
	public TimeSpan PollInterval {
		get;
		init;
	} = TimeSpan.FromMilliseconds(100);

	/// <summary>
	/// 変換の停止と古いセグメントの削除を行う間隔
	/// </summary>
	public TimeSpan MaintenanceInterval {
		get;
		init;
	} = TimeSpan.FromSeconds(5);

	/// <summary>
	/// 動画の解析とエンコーダーの確認を待つ時間の上限
	/// </summary>
	public TimeSpan ProbeTimeout {
		get;
		init;
	} = TimeSpan.FromSeconds(30);

	/// <summary>
	/// 1 回の要求の中で変換をやり直す回数の上限（離れた位置への要求が重なって、変換の開始と停止を繰り返さないようにする）
	/// </summary>
	public int MaxRestartsPerRequest {
		get;
		init;
	} = 2;
}