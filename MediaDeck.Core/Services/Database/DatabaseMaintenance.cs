using System.Data;
using System.Globalization;
using MediaDeck.Composition.Database;
using Microsoft.Extensions.Logging;

namespace MediaDeck.Core.Services.Database;

/// <summary>
/// SQLite データベースのジャーナルモード設定と終了時の最適化を行うユーティリティ。
/// </summary>
public static class DatabaseMaintenance {
	/// <summary>
	/// 終了時に VACUUM を行う空きページ率のしきい値。
	/// 毎回 VACUUM すると DB の大きさに比例して終了が遅くなるため、空きが十分に溜まったときだけ行う。
	/// </summary>
	public const double VacuumFreePageRatioThreshold = 0.25;

	/// <summary>
	/// ジャーナルモードを WAL に設定します。WAL は DB ファイルに保存されるため、一度設定すれば以降の接続にも適用されます。
	/// WAL にすると、書き込み中でも読み取りがブロックされず、書き込みごとの同期も減ります。
	/// </summary>
	/// <param name="db">データベースコンテキスト。</param>
	/// <returns>設定後のジャーナルモード（ファイル以外の DB では "memory" など WAL 以外になる）。</returns>
	public static string EnableWriteAheadLog(MediaDeckDbContext db) {
		return Convert.ToString(ExecuteScalar(db, "PRAGMA journal_mode=WAL;"), CultureInfo.InvariantCulture) ?? string.Empty;
	}

	/// <summary>
	/// 終了時の最適化を行います。統計情報の更新（PRAGMA optimize）は毎回行い、
	/// VACUUM は空きページが <see cref="VacuumFreePageRatioThreshold"/> 以上のときだけ行います。
	/// </summary>
	/// <param name="db">データベースコンテキスト。</param>
	/// <param name="logger">ロガー。</param>
	/// <returns>VACUUM を行った場合は <c>true</c>。</returns>
	public static bool OptimizeOnShutdown(MediaDeckDbContext db, ILogger logger) {
		ExecuteScalar(db, "PRAGMA optimize;");

		var pageCount = Convert.ToInt64(ExecuteScalar(db, "PRAGMA page_count;"), CultureInfo.InvariantCulture);
		var freePageCount = Convert.ToInt64(ExecuteScalar(db, "PRAGMA freelist_count;"), CultureInfo.InvariantCulture);
		if (!ShouldVacuum(pageCount, freePageCount)) {
			return false;
		}

		logger.LogInformation("空きページが多いため、データベースを最適化（VACUUM）します。PageCount={PageCount}, FreePageCount={FreePageCount}", pageCount, freePageCount);
		ExecuteScalar(db, "VACUUM;");
		return true;
	}

	/// <summary>
	/// VACUUM を行うべきかどうかを、全ページ数と空きページ数から判定します。
	/// </summary>
	/// <param name="pageCount">全ページ数。</param>
	/// <param name="freePageCount">空きページ数。</param>
	/// <returns>空きページ率がしきい値以上の場合は <c>true</c>。</returns>
	public static bool ShouldVacuum(long pageCount, long freePageCount) {
		if (pageCount <= 0 || freePageCount <= 0) {
			return false;
		}
		return (double)freePageCount / pageCount >= VacuumFreePageRatioThreshold;
	}

	/// <summary>
	/// SQL を実行し、最初の行の最初の列を返します。
	/// </summary>
	/// <param name="db">データベースコンテキスト。</param>
	/// <param name="sql">実行する SQL。</param>
	/// <returns>結果の値。</returns>
	private static object? ExecuteScalar(MediaDeckDbContext db, string sql) {
		var connection = db.Database.GetDbConnection();
		var shouldClose = connection.State != ConnectionState.Open;
		if (shouldClose) {
			connection.Open();
		}
		try {
			using var command = connection.CreateCommand();
			command.CommandText = sql;
			return command.ExecuteScalar();
		} finally {
			if (shouldClose) {
				connection.Close();
			}
		}
	}
}