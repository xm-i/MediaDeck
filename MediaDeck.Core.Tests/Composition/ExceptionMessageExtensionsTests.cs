using MediaDeck.Composition.Interfaces;
using Moq;
using Shouldly;

namespace MediaDeck.Core.Tests.Composition;

/// <summary>
/// <see cref="ExceptionMessageExtensions"/> の単体テスト。
/// </summary>
public sealed class ExceptionMessageExtensionsTests {
	/// <summary>
	/// よくある例外は、表示言語の文言にすることを検証します。
	/// </summary>
	/// <param name="exceptionType">例外の種類</param>
	/// <param name="expectedKey">文言のリソースキー</param>
	[Theory]
	[InlineData(typeof(UnauthorizedAccessException), "Common_Error_AccessDenied")]
	[InlineData(typeof(FileNotFoundException), "Common_Error_FileNotFound")]
	[InlineData(typeof(DirectoryNotFoundException), "Common_Error_FileNotFound")]
	[InlineData(typeof(PathTooLongException), "Common_Error_PathTooLong")]
	[InlineData(typeof(TimeoutException), "Common_Error_Timeout")]
	[InlineData(typeof(OutOfMemoryException), "Common_Error_OutOfMemory")]
	public void GetErrorMessage_MapsKnownExceptions(Type exceptionType, string expectedKey) {
		var exception = (Exception)Activator.CreateInstance(exceptionType, "OS の言語のメッセージ")!;

		CreateProvider().GetErrorMessage(exception).ShouldBe($"[{expectedKey}]");
	}

	/// <summary>
	/// 共有違反・ディスクの空き容量不足の <see cref="IOException"/> は、HRESULT から文言を選ぶことを検証します。
	/// </summary>
	/// <param name="hResult">HRESULT</param>
	/// <param name="expectedKey">文言のリソースキー</param>
	[Theory]
	[InlineData(unchecked((int)0x80070020), "Common_Error_FileInUse")]
	[InlineData(unchecked((int)0x80070021), "Common_Error_FileInUse")]
	[InlineData(unchecked((int)0x80070070), "Common_Error_DiskFull")]
	[InlineData(unchecked((int)0x80070027), "Common_Error_DiskFull")]
	public void GetErrorMessage_MapsIOExceptionByHResult(int hResult, string expectedKey) {
		CreateProvider().GetErrorMessage(new IOException("message", hResult)).ShouldBe($"[{expectedKey}]");
	}

	/// <summary>
	/// 例外が 1 つだけの <see cref="AggregateException"/> は中身で判定し、
	/// 表示用に翻訳したメッセージで包み直した例外は内部例外で上書きしないことを検証します。
	/// </summary>
	[Fact]
	public void GetErrorMessage_UnwrapsSingleAggregateButNotInnerException() {
		var sp = CreateProvider();

		sp.GetErrorMessage(new AggregateException(new UnauthorizedAccessException())).ShouldBe("[Common_Error_AccessDenied]");
		sp.GetErrorMessage(new AggregateException(new InvalidOperationException(" 内側 "))).ShouldBe("内側");
		sp.GetErrorMessage(new InvalidOperationException("翻訳済みの文言", new UnauthorizedAccessException())).ShouldBe("翻訳済みの文言");
	}

	/// <summary>
	/// よくある例外でない場合や、文言のリソースが見つからない場合は、元のメッセージを使うことを検証します。
	/// </summary>
	[Fact]
	public void GetErrorMessage_FallsBackToOriginalMessage() {
		CreateProvider().GetErrorMessage(new InvalidOperationException("元のメッセージ")).ShouldBe("元のメッセージ");

		var missing = new Mock<IStringProvider>();
		missing.Setup(x => x.GetString(It.IsAny<string>())).Returns((string key) => key);
		missing.Object.GetErrorMessage(new TimeoutException("元のメッセージ")).ShouldBe("元のメッセージ");
	}

	/// <summary>
	/// リソースキーを括弧で囲んだ文言を返す文字列プロバイダーを作ります。
	/// </summary>
	/// <returns>文字列プロバイダー</returns>
	private static IStringProvider CreateProvider() {
		var mock = new Mock<IStringProvider>();
		mock.Setup(x => x.GetString(It.IsAny<string>())).Returns((string key) => $"[{key}]");
		return mock.Object;
	}
}