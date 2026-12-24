using MediaDeck.Common.Utilities;
using Shouldly;

namespace MediaDeck.Core.Tests.Common;

/// <summary>
/// <see cref="FileLockUtility"/> の単体テスト。
/// </summary>
public class FileLockUtilityTests {
	private const int SharingViolation = unchecked((int)0x80070020);
	private const int LockViolation = unchecked((int)0x80070021);

	/// <summary>
	/// 共有違反・ロック違反の HResult（ネストされた内部例外や AggregateException を含む）を正しく判定することを検証します。
	/// </summary>
	[Fact]
	public void IsSharingViolation_DetectsDirectAndNestedLockExceptions() {
		FileLockUtility.IsSharingViolation(new IOException("sharing", SharingViolation)).ShouldBeTrue();
		FileLockUtility.IsSharingViolation(new IOException("lock", LockViolation)).ShouldBeTrue();
		FileLockUtility.IsSharingViolation(new InvalidOperationException("outer", new IOException("inner", SharingViolation))).ShouldBeTrue();
		FileLockUtility.IsSharingViolation(new AggregateException(new IOException("agg", LockViolation))).ShouldBeTrue();

		FileLockUtility.IsSharingViolation(new IOException("other io")).ShouldBeFalse();
		FileLockUtility.IsSharingViolation(new FileNotFoundException("missing")).ShouldBeFalse();
		FileLockUtility.IsSharingViolation(null).ShouldBeFalse();
	}

	/// <summary>
	/// 例外メッセージの整形で空白補完および長文トリミングが行われることを検証します。
	/// </summary>
	[Fact]
	public void FormatErrorMessage_TrimsAndTruncatesLongMessages() {
		FileLockUtility.FormatErrorMessage(new InvalidDataException("  broken header  ")).ShouldBe("broken header");
		FileLockUtility.FormatErrorMessage(new InvalidDataException(string.Empty)).ShouldBe("InvalidDataException");

		var longMessage = new string('a', 600);
		var formatted = FileLockUtility.FormatErrorMessage(new InvalidOperationException(longMessage));
		formatted.Length.ShouldBe(500);
		formatted.ShouldEndWith("...");
	}
}