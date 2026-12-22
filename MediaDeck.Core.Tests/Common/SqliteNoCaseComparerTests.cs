using MediaDeck.Common.Utilities;
using Microsoft.Data.Sqlite;
using Shouldly;

namespace MediaDeck.Core.Tests.Common;

/// <summary>
/// <see cref="SqliteNoCaseComparer"/> の単体テスト。
/// </summary>
public class SqliteNoCaseComparerTests {
	/// <summary>
	/// 英字の大小、アクセント付きの文字、全角文字、絵文字、前方一致を含む文字列で、比較結果が SQLite の NOCASE と一致することを検証します。
	/// </summary>
	[Fact]
	public void Compare_MatchesSqliteNoCase() {
		string[] values = ["", "a", "A", "ab", "AB", "Zoo", "apple", "[", "_", "é", "É", "ａ", "Ａ", "あ", "\uFF5E", "\U0001F600", "a\U0001F600", "A\uFF5E"];
		using var connection = new SqliteConnection("Data Source=:memory:");
		connection.Open();
		using var command = connection.CreateCommand();
		command.CommandText = "SELECT CASE WHEN $x = $y COLLATE NOCASE THEN 0 WHEN $x < $y COLLATE NOCASE THEN -1 ELSE 1 END";
		var left = command.Parameters.Add("$x", SqliteType.Text);
		var right = command.Parameters.Add("$y", SqliteType.Text);

		foreach (var x in values) {
			foreach (var y in values) {
				left.Value = x;
				right.Value = y;
				var expected = Convert.ToInt32(command.ExecuteScalar(), null);

				Math.Sign(SqliteNoCaseComparer.Instance.Compare(x, y)).ShouldBe(expected, $"{x} / {y}");
				if (expected == 0) {
					SqliteNoCaseComparer.Instance.GetHashCode(x).ShouldBe(SqliteNoCaseComparer.Instance.GetHashCode(y));
				}
			}
		}
	}
}