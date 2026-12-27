namespace MediaDeck.Core.Tests;

/// <summary>
/// テストで、起きるはずのことを待つ時間の上限。
/// </summary>
/// <remarks>
/// 上限は、止まったテストを終わらせるためのものです。成功するときは待っていたことが起きしだい先へ進むため、長くしてもテストは遅くなりません。
/// 短くすると、CPU が忙しくて処理がなかなか始まらないだけのときにも失敗します。
/// 時間切れになること自体を確かめるテストでは使わず、短い時間を直接指定してください。
/// </remarks>
internal static class TestTimeouts {
	/// <summary>
	/// 上限（ミリ秒）。属性の引数のように、定数が必要なところで使います。
	/// </summary>
	public const int WaitMilliseconds = 60_000;

	/// <summary>
	/// 上限。
	/// </summary>
	public static readonly TimeSpan Wait = TimeSpan.FromMilliseconds(WaitMilliseconds);
}