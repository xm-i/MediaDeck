using MediaDeck.Composition.Database;
using MediaDeck.Composition.Objects;
using MediaDeck.Composition.Tables;
using MediaDeck.Core.Models.NotificationDispatcher;

namespace MediaDeck.Core.Models.CustomProperties;

/// <summary>
/// ファイルに入れたカスタムプロパティの値を読み書きするクラス。
/// </summary>
[Inject(InjectServiceLifetime.Transient)]
public class CustomPropertyValueEditor {
	private readonly IDbContextFactory<MediaDeckDbContext> _dbFactory;
	private readonly IDatabaseWriteCoordinator _databaseWriteCoordinator;

	/// <summary>
	/// <see cref="CustomPropertyValueEditor"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="dbFactory">データベースコンテキストファクトリー</param>
	/// <param name="databaseWriteCoordinator">データベース書き込み直列化サービス</param>
	public CustomPropertyValueEditor(IDbContextFactory<MediaDeckDbContext> dbFactory, IDatabaseWriteCoordinator databaseWriteCoordinator) {
		this._dbFactory = dbFactory;
		this._databaseWriteCoordinator = databaseWriteCoordinator;
	}

	/// <summary>
	/// 指定したファイルの値を読みます。
	/// </summary>
	/// <param name="mediaItemIds">ファイルの ID</param>
	/// <param name="cancellationToken">キャンセルトークン</param>
	/// <returns>ファイルの ID ごとの値。値の入っていないファイルも含む</returns>
	public Task<Dictionary<long, CustomPropertyValueSet>> ReadAsync(IReadOnlyCollection<long> mediaItemIds, CancellationToken cancellationToken = default) {
		// SQLite の非同期メソッドは呼び出したスレッドで最後まで実行されるため、UI スレッドを止めないよう別スレッドで読む
		return Task.Run(
			async () => {
				await using var db = await this._dbFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
				return await CustomPropertyValueQuery.ReadAsync(db, mediaItemIds, cancellationToken).ConfigureAwait(false);
			},
			cancellationToken);
	}

	/// <summary>
	/// 指定したファイルすべての値を、1 つの値に置き換えます。
	/// </summary>
	/// <param name="mediaItemIds">ファイルの ID</param>
	/// <param name="customPropertyId">カスタムプロパティID</param>
	/// <param name="value">新しい値</param>
	/// <returns>保存と通知が終わると完了するタスク</returns>
	public Task SetAsync(IReadOnlyCollection<long> mediaItemIds, int customPropertyId, CustomPropertyValue value) {
		ArgumentNullException.ThrowIfNull(value);
		return this.UpdateAsync(mediaItemIds, async (db, chunk, ct) => {
			await QueryValues(db, chunk, customPropertyId).ExecuteDeleteAsync(ct).ConfigureAwait(false);
			if (!await CanInsertAsync(db, customPropertyId, value, ct).ConfigureAwait(false)) {
				return;
			}
			var registeredIds = await ReadRegisteredIdsAsync(db, chunk, ct).ConfigureAwait(false);
			db.MediaItemCustomProperties.AddRange(registeredIds.Select(id => CreateRow(id, customPropertyId, 0, value)));
		});
	}

	/// <summary>
	/// 指定したファイルすべてに、値を 1 つ足します。同じ値が入っているファイルには足しません。
	/// </summary>
	/// <param name="mediaItemIds">ファイルの ID</param>
	/// <param name="customPropertyId">カスタムプロパティID</param>
	/// <param name="value">足す値</param>
	/// <returns>保存と通知が終わると完了するタスク</returns>
	public Task AddAsync(IReadOnlyCollection<long> mediaItemIds, int customPropertyId, CustomPropertyValue value) {
		ArgumentNullException.ThrowIfNull(value);
		return this.UpdateAsync(mediaItemIds, async (db, chunk, ct) => {
			if (!await CanInsertAsync(db, customPropertyId, value, ct).ConfigureAwait(false)) {
				return;
			}
			var registeredIds = await ReadRegisteredIdsAsync(db, chunk, ct).ConfigureAwait(false);
			var rows = (await QueryValues(db, chunk, customPropertyId).AsNoTracking().ToListAsync(ct).ConfigureAwait(false)).ToLookup(x => x.MediaItemId);
			foreach (var id in registeredIds.Where(id => !rows[id].Any(x => CustomPropertyValueQuery.ToValue(x) == value))) {
				var seq = rows[id].Select(x => x.Seq + 1).DefaultIfEmpty(0).Max();
				db.MediaItemCustomProperties.Add(CreateRow(id, customPropertyId, seq, value));
			}
		});
	}

	/// <summary>
	/// 指定したファイルすべてから、値を 1 つ外します。
	/// </summary>
	/// <param name="mediaItemIds">ファイルの ID</param>
	/// <param name="customPropertyId">カスタムプロパティID</param>
	/// <param name="value">外す値</param>
	/// <returns>保存と通知が終わると完了するタスク</returns>
	public Task RemoveAsync(IReadOnlyCollection<long> mediaItemIds, int customPropertyId, CustomPropertyValue value) {
		ArgumentNullException.ThrowIfNull(value);
		return this.UpdateAsync(mediaItemIds, (db, chunk, ct) => QueryValues(db, chunk, customPropertyId)
			.Where(x => x.Value == value.Text && x.NumberValue.Equals(value.Number) && x.CustomPropertyChoiceId == value.ChoiceId)
			.ExecuteDeleteAsync(ct));
	}

	/// <summary>
	/// 指定したファイルすべてから、カスタムプロパティの値をすべて外します。
	/// </summary>
	/// <param name="mediaItemIds">ファイルの ID</param>
	/// <param name="customPropertyId">カスタムプロパティID</param>
	/// <returns>保存と通知が終わると完了するタスク</returns>
	public Task ClearAsync(IReadOnlyCollection<long> mediaItemIds, int customPropertyId) {
		return this.UpdateAsync(mediaItemIds, (db, chunk, ct) => QueryValues(db, chunk, customPropertyId).ExecuteDeleteAsync(ct));
	}

	/// <summary>
	/// 値の行を、指定したファイルとカスタムプロパティに絞り込みます。
	/// </summary>
	/// <param name="db">データベースコンテキスト</param>
	/// <param name="mediaItemIds">ファイルの ID。1 回のクエリで指定できる数まで</param>
	/// <param name="customPropertyId">カスタムプロパティID</param>
	/// <returns>行のクエリ</returns>
	private static IQueryable<MediaItemCustomProperty> QueryValues(MediaDeckDbContext db, long[] mediaItemIds, int customPropertyId) {
		return db.MediaItemCustomProperties.Where(x => mediaItemIds.Contains(x.MediaItemId) && x.CustomPropertyId == customPropertyId);
	}

	/// <summary>
	/// カスタムプロパティと選択肢が残っているかどうかを判定します。入力している間に、別の画面で削除されることがあります。
	/// </summary>
	/// <param name="db">データベースコンテキスト</param>
	/// <param name="customPropertyId">カスタムプロパティID</param>
	/// <param name="value">入れる値</param>
	/// <param name="cancellationToken">キャンセルトークン</param>
	/// <returns>値を入れられる場合は <c>true</c></returns>
	private static Task<bool> CanInsertAsync(MediaDeckDbContext db, int customPropertyId, CustomPropertyValue value, CancellationToken cancellationToken) {
		return value.ChoiceId is { } choiceId
			? db.CustomPropertyChoices.AnyAsync(x => x.CustomPropertyChoiceId == choiceId && x.CustomPropertyId == customPropertyId, cancellationToken)
			: db.CustomProperties.AnyAsync(x => x.CustomPropertyId == customPropertyId, cancellationToken);
	}

	/// <summary>
	/// 登録が残っているファイルの ID だけを取り出します。
	/// </summary>
	/// <param name="db">データベースコンテキスト</param>
	/// <param name="mediaItemIds">ファイルの ID</param>
	/// <param name="cancellationToken">キャンセルトークン</param>
	/// <returns>登録が残っているファイルの ID</returns>
	private static Task<long[]> ReadRegisteredIdsAsync(MediaDeckDbContext db, long[] mediaItemIds, CancellationToken cancellationToken) {
		return db.MediaItems.Where(x => mediaItemIds.Contains(x.MediaItemId)).Select(x => x.MediaItemId).ToArrayAsync(cancellationToken);
	}

	/// <summary>
	/// 値の行を作成します。
	/// </summary>
	/// <param name="mediaItemId">ファイルの ID</param>
	/// <param name="customPropertyId">カスタムプロパティID</param>
	/// <param name="seq">値の順番</param>
	/// <param name="value">値</param>
	/// <returns>行</returns>
	private static MediaItemCustomProperty CreateRow(long mediaItemId, int customPropertyId, int seq, CustomPropertyValue value) {
		return new MediaItemCustomProperty {
			MediaItemId = mediaItemId,
			CustomPropertyId = customPropertyId,
			Seq = seq,
			Value = value.Text,
			NumberValue = value.Number,
			CustomPropertyChoiceId = value.ChoiceId,
		};
	}

	/// <summary>
	/// 値を変えて保存し、新しい値を知らせます。途中で失敗した場合は、どのファイルの値も変わりません。
	/// </summary>
	/// <param name="mediaItemIds">ファイルの ID</param>
	/// <param name="change">1 回のクエリで指定できる数ずつ、値を変える処理</param>
	/// <returns>保存と通知が終わると完了するタスク</returns>
	private async Task UpdateAsync(IReadOnlyCollection<long> mediaItemIds, Func<MediaDeckDbContext, long[], CancellationToken, Task> change) {
		ArgumentNullException.ThrowIfNull(mediaItemIds);
		if (mediaItemIds.Count == 0) {
			return;
		}

		// 書き込みの受け付けは、呼び出しから戻る前に済ませる（続けて変えた順に保存し、アプリの終了時も書き終わるまで待つため）。
		// 変更の通知は画面が直接受け取るので、保存のあとは呼び出し元のコンテキストに戻る
		var values = await this._databaseWriteCoordinator.ExecuteAsync(ct => Task.Run(
			async () => {
				await using var db = await this._dbFactory.CreateDbContextAsync(ct).ConfigureAwait(false);
				await using var transaction = await db.Database.BeginTransactionAsync(ct).ConfigureAwait(false);
				foreach (var chunk in mediaItemIds.Distinct().Chunk(DatabaseQueryLimits.IdChunkSize)) {
					await change(db, chunk, ct).ConfigureAwait(false);
					await db.SaveChangesAsync(ct).ConfigureAwait(false);
					db.ChangeTracker.Clear();
				}
				await transaction.CommitAsync(ct).ConfigureAwait(false);
				return await CustomPropertyValueQuery.ReadAsync(db, mediaItemIds, ct).ConfigureAwait(false);
			},
			ct));
		FileNotifications.CustomPropertiesUpdated.OnNext(values);
	}
}