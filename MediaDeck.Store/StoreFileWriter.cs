using MediaDeck.Common.Utilities;
using Microsoft.Extensions.Logging;

namespace MediaDeck.Store;

/// <summary>
/// 設定や状態の内容を 1 つのファイルへ書き込むクラスです。明示的な保存と自動保存が重なっても、古い内容で新しい内容を上書きしません。
/// </summary>
/// <param name="getFilePath">保存先のファイルパスを取得する処理</param>
/// <param name="createJson">現在の内容を写し取り、保存する JSON を作る処理</param>
/// <param name="ensureWritable">書き込む直前に呼ぶ、上書きしてよいことを確かめる処理。上書きできない場合は例外を送出する</param>
/// <param name="logger">ロガー</param>
internal sealed class StoreFileWriter(Func<string> getFilePath, Func<string> createJson, Action ensureWritable, ILogger logger) {
	/// <summary>
	/// 書き込みの排他用ロック。
	/// </summary>
	private readonly Lock _writeLock = new();

	/// <summary>
	/// 最後に写し取った内容の番号。
	/// </summary>
	private long _latestSnapshotNumber;

	/// <summary>
	/// 最後に書き込んだ内容の番号。これより前に写し取った内容は書き込まない。
	/// </summary>
	private long _writtenSnapshotNumber;

	/// <summary>
	/// ファイルにある内容。分からない場合は <c>null</c>。
	/// </summary>
	private volatile string? _savedJson;

	/// <summary>
	/// 直前の自動保存に失敗したかどうか。同じ失敗を繰り返し記録しないために使う。
	/// </summary>
	private volatile bool _isAutoSaveFailing;

	/// <summary>
	/// 読み込んだファイルの内容を、自動保存で変更の有無を比べる基準にします。
	/// </summary>
	/// <param name="json">ファイルの内容</param>
	public void SetSavedJson(string json) {
		this._savedJson = json;
	}

	/// <summary>
	/// 現在の内容を、変更の有無にかかわらず書き込みます。失敗した場合は例外を送出します。
	/// </summary>
	public void Save() {
		lock (this._writeLock) {
			var number = Interlocked.Increment(ref this._latestSnapshotNumber);
			this.Write(number, createJson());
		}
	}

	/// <summary>
	/// 現在の内容を呼び出したスレッドで写し取り、ファイルの内容から変わっていればバックグラウンドで書き込みます。
	/// 失敗しても例外は送出しません。次の呼び出しでもう一度試します。
	/// </summary>
	/// <returns>書き込みの完了を表すタスク</returns>
	public Task AutoSaveAsync() {
		try {
			var number = Interlocked.Increment(ref this._latestSnapshotNumber);
			var json = createJson();
			return json == this._savedJson
				? Task.CompletedTask
				: Task.Run(() => this.WriteForAutoSave(number, json));
		} catch (Exception ex) {
			this.LogAutoSaveFailure(ex);
			return Task.CompletedTask;
		}
	}

	/// <summary>
	/// 自動保存の内容を書き込みます。待っている間に新しい内容が書き込まれていた場合は何もしません。
	/// </summary>
	/// <param name="number">写し取った内容の番号</param>
	/// <param name="json">書き込む内容</param>
	private void WriteForAutoSave(long number, string json) {
		try {
			lock (this._writeLock) {
				if (number < this._writtenSnapshotNumber) {
					return;
				}
				this.Write(number, json);
			}
			this._isAutoSaveFailing = false;
			logger.LogDebug("変更を自動保存しました: {FilePath}", getFilePath());
		} catch (Exception ex) {
			this.LogAutoSaveFailure(ex);
		}
	}

	/// <summary>
	/// 内容を書き込みます。<see cref="_writeLock"/> を取得した状態で呼び出してください。
	/// </summary>
	/// <param name="number">写し取った内容の番号</param>
	/// <param name="json">書き込む内容</param>
	private void Write(long number, string json) {
		ensureWritable();
		// 書き込み途中で終了しても既存のファイルが壊れないよう、一時ファイル経由で置き換える
		SafeFileUtility.WriteAllTextAtomic(getFilePath(), json);
		this._writtenSnapshotNumber = number;
		this._savedJson = json;
	}

	/// <summary>
	/// 自動保存の失敗を、続けて失敗している間は最初の 1 回だけ記録します。
	/// </summary>
	/// <param name="exception">発生した例外</param>
	private void LogAutoSaveFailure(Exception exception) {
		if (this._isAutoSaveFailing) {
			return;
		}
		this._isAutoSaveFailing = true;
		logger.LogWarning(exception, "自動保存に失敗しました。次の自動保存でもう一度試します: {FilePath}", getFilePath());
	}
}