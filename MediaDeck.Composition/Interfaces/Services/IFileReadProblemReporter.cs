namespace MediaDeck.Composition.Interfaces.Services;

/// <summary>
/// ファイル登録時に内容を読み込めなかったファイルや、登録に失敗したファイルを利用者へ知らせるサービスインターフェース。
/// 一括スキャンで多数のファイルが該当しても通知が溢れないよう、実装側で短時間分をまとめて通知します。
/// </summary>
public interface IFileReadProblemReporter {
	/// <summary>
	/// 内容を読み込めなかったため、サムネイルなしで登録したファイルを報告します。
	/// </summary>
	/// <param name="filePath">対象ファイルのフルパス。</param>
	public void ReportUnreadable(string filePath);

	/// <summary>
	/// 登録に失敗したファイルを報告します。
	/// </summary>
	/// <param name="filePath">対象ファイルのフルパス。</param>
	public void ReportRegistrationFailed(string filePath);
}