using MediaDeck.Common.Base;

namespace MediaDeck.Composition.Interfaces.Services;

/// <summary>
/// データベースへの書き込み処理をアプリケーション内で直列化するサービスです。
/// </summary>
public interface IDatabaseWriteCoordinator : IServiceBase {
	/// <summary>
	/// データベースへの書き込み処理を排他実行します。
	/// </summary>
	/// <param name="operation">排他実行する処理</param>
	/// <param name="ct">キャンセルトークン</param>
	public Task ExecuteAsync(Func<CancellationToken, Task> operation, CancellationToken ct = default);

	/// <summary>
	/// 戻り値を持つデータベースへの書き込み処理を排他実行します。
	/// </summary>
	/// <typeparam name="T">戻り値の型</typeparam>
	/// <param name="operation">排他実行する処理</param>
	/// <param name="ct">キャンセルトークン</param>
	/// <returns>排他実行した処理の戻り値</returns>
	public Task<T> ExecuteAsync<T>(Func<CancellationToken, Task<T>> operation, CancellationToken ct = default);

	/// <summary>
	/// アプリ終了に向けて新しい書き込みの受付を止め、受付済みの書き込みの完了を待ちます。
	/// 以後の <see cref="ExecuteAsync(Func{CancellationToken, Task}, CancellationToken)"/> は <see cref="OperationCanceledException"/> になります。
	/// </summary>
	/// <returns>受付済みの書き込みがすべて終わると完了するタスク。待ち時間の上限は呼び出し側で設ける</returns>
	public Task StopAsync();
}