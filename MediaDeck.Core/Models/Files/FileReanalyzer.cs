using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces;
using MediaDeck.Composition.Interfaces.MediaItemTypes.Models;
using MediaDeck.Composition.Objects;
using MediaDeck.Composition.Tables;
using MediaDeck.Core.Models.NotificationDispatcher;

namespace MediaDeck.Core.Models.Files;

/// <summary>
/// 一括再解析の実行結果を表します。
/// </summary>
/// <param name="SucceededCount">正常状態へ復帰（または正常完了）した件数。</param>
/// <param name="FailedCount">依然として読み込みエラーとなった件数。</param>
public readonly record struct ReanalyzeBatchResult(int SucceededCount, int FailedCount);

/// <summary>
/// メディアアイテムの再読み込み・再解析を実行し、結果をユーザーへ通知するクラスです。
/// </summary>
/// <param name="fileRegistrar">ファイル登録・再解析キューを管理するサービス。</param>
/// <param name="notificationDispatcher">通知ディスパッチャー。</param>
/// <param name="stringProvider">文字列リソース。</param>
[Inject(InjectServiceLifetime.Transient)]
public class FileReanalyzer(
	FileRegistrar fileRegistrar,
	AppNotificationDispatcher notificationDispatcher,
	IStringProvider stringProvider) {
	private readonly FileRegistrar _fileRegistrar = fileRegistrar;
	private readonly AppNotificationDispatcher _notificationDispatcher = notificationDispatcher;
	private readonly IStringProvider _stringProvider = stringProvider;

	/// <summary>
	/// 指定されたメディアアイテム群を再解析し、結果に応じて通知を発行します。
	/// 途中で登録レーンが中止された場合は、残りを再解析せずに終えます。
	/// </summary>
	/// <param name="fileModels">再解析対象のメディアアイテム一覧。</param>
	/// <param name="ct">キャンセルトークン。</param>
	/// <returns>再解析結果（成功件数・エラー件数）。</returns>
	public async Task<ReanalyzeBatchResult> ReanalyzeAsync(IEnumerable<IMediaItemModel> fileModels, CancellationToken ct = default) {
		var targets = fileModels
			.Where(x => !string.IsNullOrWhiteSpace(x.FilePath))
			.DistinctBy(x => x.Id)
			.ToArray();
		if (targets.Length == 0) {
			return new ReanalyzeBatchResult(0, 0);
		}

		var succeededCount = 0;
		var failedCount = 0;
		var hasUpdated = false;
		try {
			foreach (var target in targets) {
				ct.ThrowIfCancellationRequested();
				MediaItem? updated;
				try {
					updated = await this._fileRegistrar.ReanalyzeAndWaitAsync(target.Id, target.FilePath, target.MediaType, ct).ConfigureAwait(false);
				} catch (OperationCanceledException) when (ct.IsCancellationRequested) {
					throw;
				} catch (OperationCanceledException) {
					// 登録レーンが中止された（ステータスバーの中止ボタンなど）。続けると中止したことにならないため、
					// 残りは再解析せず、中止した分は失敗に数えずに、ここまでの結果だけを通知する
					break;
				} catch (Exception) {
					// 例外の内容は登録レーン（BackgroundWorker）がログへ記録済みのため、ここでは失敗として数えて残りの再解析を続ける。
					// 途中で止めると結果が通知されず、利用者には何も起きなかったように見えてしまう
					failedCount++;
					continue;
				}
				if (updated == null) {
					continue;
				}
				hasUpdated = true;
				// ファイルが無い場合は、状態を変えずに IsExists だけが false になる。
				// 読み込み済みのファイルをクラウドからダウンロードできなかった場合は、読み込み済みのままエラーの内容だけが入る
				if (updated is { IsExists: true, HealthStatus: FileHealthStatus.Normal, ErrorMessage: null }) {
					succeededCount++;
				} else {
					failedCount++;
				}
			}
		} finally {
			// 途中でキャンセルされた場合でも、更新済みの分を複数選択の詳細ペインへ 1 回で反映する
			if (hasUpdated) {
				FileNotifications.ReanalysisBatchCompleted.OnNext(Unit.Default);
			}
		}

		this.Notify(succeededCount, failedCount);
		return new ReanalyzeBatchResult(succeededCount, failedCount);
	}

	/// <summary>
	/// 再解析の結果を通知します。
	/// </summary>
	private void Notify(int succeededCount, int failedCount) {
		if (succeededCount > 0 && failedCount == 0) {
			var message = succeededCount == 1
				? this._stringProvider.GetString("FileReanalyzer_SucceededSingle")
				: this._stringProvider.GetPluralString("FileReanalyzer_SucceededMultiple", succeededCount);
			this._notificationDispatcher.Notify.OnNext(AppNotification.Success(message));
		} else if (succeededCount == 0 && failedCount > 0) {
			var message = failedCount == 1
				? this._stringProvider.GetString("FileReanalyzer_FailedSingle")
				: this._stringProvider.GetPluralString("FileReanalyzer_FailedMultiple", failedCount);
			this._notificationDispatcher.Notify.OnNext(AppNotification.Error(
				message,
				this._stringProvider.GetString("FileReanalyzer_FailedTitle")));
		} else if (succeededCount > 0 && failedCount > 0) {
			var succeededPart = this._stringProvider.GetPluralString("FileReanalyzer_PartialSucceeded", succeededCount);
			var failedPart = this._stringProvider.GetPluralString("FileReanalyzer_PartialFailed", failedCount);
			this._notificationDispatcher.Notify.OnNext(AppNotification.Warning(
				this._stringProvider.GetString("FileReanalyzer_PartialResult", succeededPart, failedPart),
				this._stringProvider.GetString("FileReanalyzer_FailedTitle")));
		}
	}
}