using MediaDeck.Composition.Database;
using MediaDeck.Composition.Interfaces.MediaItemTypes.Models;
using MediaDeck.Core.Models.NotificationDispatcher;

namespace MediaDeck.Core.Models.Files;

/// <summary>
/// メディアアイテムの評価をまとめて変更するクラス。
/// </summary>
[Inject(InjectServiceLifetime.Transient)]
public class MediaItemRateEditor {
	/// <summary>
	/// 1 回の更新文で指定する ID の最大数（SQLite のパラメーター数の上限を超えないようにする）
	/// </summary>
	private const int UpdateChunkSize = 500;

	private readonly IDbContextFactory<MediaDeckDbContext> _dbFactory;
	private readonly IDatabaseWriteCoordinator _databaseWriteCoordinator;

	/// <summary>
	/// <see cref="MediaItemRateEditor"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="dbFactory">データベースコンテキストファクトリー</param>
	/// <param name="databaseWriteCoordinator">データベース書き込み直列化サービス</param>
	public MediaItemRateEditor(IDbContextFactory<MediaDeckDbContext> dbFactory, IDatabaseWriteCoordinator databaseWriteCoordinator) {
		this._dbFactory = dbFactory;
		this._databaseWriteCoordinator = databaseWriteCoordinator;
	}

	/// <summary>
	/// 指定したファイルすべての評価を変更します。途中で失敗した場合は、どのファイルの評価も変わりません。
	/// </summary>
	/// <param name="files">対象のファイル。DB への保存が終わってから値を書き換え、変更を通知します。</param>
	/// <param name="rate">新しい評価</param>
	/// <returns>変更前の評価の記録（対象のファイルと同じ順）。保存と画面への反映が終わると完了します</returns>
	public async Task<IReadOnlyList<MediaItemRateChange>> SetRateAsync(IReadOnlyCollection<IMediaItemModel> files, int rate) {
		ArgumentNullException.ThrowIfNull(files);
		if (files.Count == 0) {
			return [];
		}

		var ids = files.Select(x => x.Id).ToArray();
		// SQLite の非同期メソッドは呼び出したスレッドで最後まで実行されるため、UI スレッドを止めないよう別スレッドで保存する。
		// モデルの変更通知は画面が直接受け取るので、保存のあとは呼び出し元のコンテキストに戻る
		await Task.Run(() => this.SaveRateAsync(ids, rate));

		// 続けて変更した場合に前の変更が反映された値を記録できるよう、保存のあと、書き換える直前の値を取る
		MediaItemRateChange[] changes = [.. files.Select(x => new MediaItemRateChange(x, x.Rate))];
		// 通知を受けた側が集計し直しても途中の値にならないよう、すべて書き換えてから通知する
		foreach (var file in files) {
			file.Rate = rate;
		}
		foreach (var file in files) {
			file.NotifyChanged();
		}
		FileNotifications.RatesUpdated.OnNext(files);
		return changes;
	}

	/// <summary>
	/// 評価を 1 つのトランザクションで DB に保存します。
	/// </summary>
	/// <param name="ids">対象のメディアアイテムの ID 一覧</param>
	/// <param name="rate">新しい評価</param>
	/// <returns>保存の完了を表すタスク</returns>
	private async Task SaveRateAsync(long[] ids, int rate) {
		await this._databaseWriteCoordinator.ExecuteAsync(async ct => {
			await using var db = await this._dbFactory.CreateDbContextAsync(ct);
			await using var transaction = await db.Database.BeginTransactionAsync(ct);
			foreach (var chunk in ids.Chunk(UpdateChunkSize)) {
				await db.MediaItems
					.Where(x => chunk.Contains(x.MediaItemId))
					.ExecuteUpdateAsync(s => s.SetProperty(x => x.Rate, rate), ct);
			}
			await transaction.CommitAsync(ct);
		});
	}
}