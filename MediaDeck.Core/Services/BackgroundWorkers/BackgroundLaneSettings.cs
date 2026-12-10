namespace MediaDeck.Core.Services.BackgroundWorkers;

/// <summary>
/// 各バックグラウンドレーンの並行数と優先度をまとめて定義します。
/// 値を変更する場合は docs/background-worker.md のレーン一覧もあわせて更新してください。
/// </summary>
public static class BackgroundLaneSettings {
	/// <summary>
	/// ファイル登録の並行数。
	/// フォルダーグループは配下ファイルの登録後に処理する必要があり（投入順に依存）、
	/// サムネイル生成（Magick.NET / FFmpeg）のメモリ使用量も大きいため 1 とする。
	/// </summary>
	public const int RegistrationConcurrency = 1;

	/// <summary>
	/// ファイル登録の優先度。ユーザー操作・フォルダー監視の結果がすぐ一覧に出るよう高優先度とする。
	/// </summary>
	public const BackgroundWorkPriority RegistrationPriority = BackgroundWorkPriority.High;

	/// <summary>
	/// メタデータ更新の並行数。メディア種別ごとのオペレーターを共有して使うため 1 とする。
	/// </summary>
	public const int MetadataConcurrency = 1;

	/// <summary>
	/// メタデータ更新の優先度。画面から依頼される処理のため高優先度とする。
	/// </summary>
	public const BackgroundWorkPriority MetadataPriority = BackgroundWorkPriority.High;

	/// <summary>
	/// PreHash 計算の並行数。1 件あたりの読み取りは小さく、1 件ごとの DB 書き込み（直列化）が律速になるため、
	/// 並行数を上げても速くならない。HDD での読み取り位置の行き来を避けるためにも 1 とする。
	/// </summary>
	public const int PreHashConcurrency = 1;

	/// <summary>
	/// PreHash 計算の優先度。裏方の処理のため低優先度とする。
	/// </summary>
	public const BackgroundWorkPriority PreHashPriority = BackgroundWorkPriority.Low;

	/// <summary>
	/// FullHash 計算の並行数。ファイル全体を読むため、並行にするとディスクを占有しやすいので 1 とする。
	/// </summary>
	public const int FullHashConcurrency = 1;

	/// <summary>
	/// FullHash 計算の優先度。裏方の処理のため低優先度とする。
	/// </summary>
	public const BackgroundWorkPriority FullHashPriority = BackgroundWorkPriority.Low;

	/// <summary>
	/// ファイル状態更新（全件走査ジョブ）の優先度。起動時の裏方の処理のため低優先度とする。
	/// </summary>
	public const BackgroundWorkPriority FileStatusPriority = BackgroundWorkPriority.Low;

	/// <summary>
	/// ファイル状態更新の走査中に、高優先度の処理が無いか確認する間隔（件数）。
	/// </summary>
	public const int FileStatusPriorityCheckInterval = 100;
}