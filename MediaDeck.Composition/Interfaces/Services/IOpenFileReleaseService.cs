namespace MediaDeck.Composition.Interfaces.Services;

/// <summary>
/// アプリの部品が開いたままにしているファイルを、閉じさせるサービスインターフェース。
/// 動画のプレイヤーのように、使い終わってもファイルを開いたままにする部品があると、その間はファイルの名前の変更・移動・削除ができないためです。
/// </summary>
public interface IOpenFileReleaseService {
	/// <summary>
	/// ファイルを開いたままにする部品が、閉じる処理を登録します。
	/// </summary>
	/// <param name="closeFiles">渡されたパスのファイルを開いていれば閉じる処理。UI スレッドで呼び出されます。</param>
	/// <returns>登録を取り消す <see cref="IDisposable"/>。</returns>
	public IDisposable Register(Action<IReadOnlySet<string>> closeFiles);

	/// <summary>
	/// 指定したファイルを開いている部品に、閉じさせます。どのスレッドから呼んでもよく、閉じるのを待ってから戻ります。
	/// 閉じる処理で例外が起きても、呼び出し元には伝えません。
	/// </summary>
	/// <param name="filePaths">閉じさせるファイルのパス。</param>
	/// <returns>閉じる処理を表すタスク。</returns>
	public Task ReleaseAsync(IEnumerable<string> filePaths);
}