namespace MediaDeck.WebViewer.Security;

/// <summary>
/// 証明書を HTTPS で使えなかった理由
/// </summary>
internal enum WebViewerCertificateError {
	/// <summary>
	/// ファイルが大きすぎる
	/// </summary>
	FileTooLarge,

	/// <summary>
	/// 形式が正しくない、またはパスワードが違う
	/// </summary>
	InvalidFileOrPassword,

	/// <summary>
	/// 秘密鍵が含まれていない
	/// </summary>
	NoPrivateKey,

	/// <summary>
	/// 秘密鍵が暗号化されているが、パスワードが指定されていない
	/// </summary>
	PasswordRequired,
}

/// <summary>
/// 証明書を HTTPS で使えなかったことを表す例外。メッセージは開発者向け（ログ用）の英語で、
/// 画面には <see cref="Error"/> からリソースの文言を出す。
/// </summary>
/// <param name="error">理由</param>
/// <param name="innerException">原因の例外</param>
internal sealed class WebViewerCertificateException(WebViewerCertificateError error, Exception? innerException = null)
	: Exception($"The Web viewer certificate cannot be used: {error}", innerException) {
	/// <summary>
	/// 理由
	/// </summary>
	public WebViewerCertificateError Error {
		get;
	} = error;
}