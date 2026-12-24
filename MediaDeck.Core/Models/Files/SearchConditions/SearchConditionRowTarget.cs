namespace MediaDeck.Core.Models.Files.SearchConditions;

/// <summary>
/// 左ペインなどから検索条件を追加・適用する先の指定種別を表します。
/// </summary>
public enum SearchConditionRowTargetKind {
	/// <summary>指定した行に適用します。</summary>
	Row,

	/// <summary>すべての行に適用します。</summary>
	AllRows,

	/// <summary>新しい OR 行を末尾に追加して適用します。</summary>
	NewRow,
}

/// <summary>
/// 検索条件を追加・適用する先の行の指定を表します。
/// </summary>
/// <param name="Kind">適用先の種別。</param>
/// <param name="RowIndex">対象行のインデックス、または <see cref="SearchConditionRowTargetKind.AllRows"/> 時の最小行数・<see cref="SearchConditionRowTargetKind.NewRow"/> 時の行インデックス（未指定時は -1）。</param>
public readonly record struct SearchConditionRowTarget(SearchConditionRowTargetKind Kind, int RowIndex = 0) {
	/// <summary>
	/// 先頭の行（1 行目）を表すターゲットを取得します。
	/// </summary>
	public static SearchConditionRowTarget FirstRow {
		get {
			return new SearchConditionRowTarget(SearchConditionRowTargetKind.Row, 0);
		}
	}

	/// <summary>
	/// 指定した行番号（0 始まり）を対象とするターゲットを生成します。
	/// </summary>
	/// <param name="rowIndex">行番号（0 以上）。</param>
	/// <returns>指定行のターゲット。</returns>
	public static SearchConditionRowTarget ForRow(int rowIndex) {
		ArgumentOutOfRangeException.ThrowIfNegative(rowIndex);
		return new SearchConditionRowTarget(SearchConditionRowTargetKind.Row, rowIndex);
	}

	/// <summary>
	/// すべての行を対象とするターゲットを生成します。
	/// </summary>
	/// <param name="rowCount">未確定行を含めた最小行数（0 以上）。</param>
	/// <returns>全行対象のターゲット。</returns>
	public static SearchConditionRowTarget ForAllRows(int rowCount = 0) {
		ArgumentOutOfRangeException.ThrowIfNegative(rowCount);
		return new SearchConditionRowTarget(SearchConditionRowTargetKind.AllRows, rowCount);
	}

	/// <summary>
	/// 新しい OR 行を対象とするターゲットを生成します。
	/// </summary>
	/// <param name="rowIndex">追加先の行番号。現在の末尾に新しい行を足す場合は -1。</param>
	/// <returns>新規行のターゲット。</returns>
	public static SearchConditionRowTarget ForNewRow(int rowIndex = -1) {
		return new SearchConditionRowTarget(SearchConditionRowTargetKind.NewRow, rowIndex);
	}
}