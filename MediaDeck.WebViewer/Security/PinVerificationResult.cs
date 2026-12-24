namespace MediaDeck.WebViewer.Security;

/// <summary>
/// PIN 照合の結果
/// </summary>
/// <param name="Status">照合結果の種別</param>
/// <param name="SessionId">成功した場合に発行したセッション ID。それ以外は <c>null</c></param>
/// <param name="RetryAfter">試行回数の上限に達している場合の、再試行できるまでの時間。それ以外は <c>null</c></param>
internal sealed record PinVerificationResult(PinVerificationStatus Status, string? SessionId, TimeSpan? RetryAfter) {
	/// <summary>
	/// 成功の結果を生成します。
	/// </summary>
	/// <param name="sessionId">発行したセッション ID</param>
	/// <returns>照合結果</returns>
	public static PinVerificationResult Success(string sessionId) {
		return new(PinVerificationStatus.Success, sessionId, null);
	}

	/// <summary>
	/// PIN が一致しなかった結果を生成します。
	/// </summary>
	/// <returns>照合結果</returns>
	public static PinVerificationResult Invalid() {
		return new(PinVerificationStatus.Invalid, null, null);
	}

	/// <summary>
	/// 試行回数の上限に達して受け付けなかった結果を生成します。
	/// </summary>
	/// <param name="retryAfter">再試行できるまでの時間</param>
	/// <returns>照合結果</returns>
	public static PinVerificationResult LockedOut(TimeSpan retryAfter) {
		return new(PinVerificationStatus.LockedOut, null, retryAfter);
	}
}

/// <summary>
/// PIN 照合結果の種別
/// </summary>
internal enum PinVerificationStatus {
	/// <summary>
	/// 一致した
	/// </summary>
	Success,

	/// <summary>
	/// 一致しなかった
	/// </summary>
	Invalid,

	/// <summary>
	/// 試行回数の上限に達しているため照合しなかった
	/// </summary>
	LockedOut
}