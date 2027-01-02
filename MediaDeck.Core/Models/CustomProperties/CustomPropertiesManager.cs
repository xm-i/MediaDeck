using MediaDeck.Common.Base;
using MediaDeck.Common.Utilities;
using MediaDeck.Composition.Constants;
using MediaDeck.Composition.Database;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Stores.Config.Model;
using MediaDeck.Composition.Stores.Config.Model.Objects;
using MediaDeck.Composition.Tables;

namespace MediaDeck.Core.Models.CustomProperties;

/// <summary>
/// カスタムプロパティの設定を管理するクラス。変更はすぐに DB へ保存し、<see cref="Definitions"/> を新しい内容に置き換える。
/// </summary>
[Inject(InjectServiceLifetime.Singleton)]
public class CustomPropertiesManager : ModelBase {
	private readonly IDbContextFactory<MediaDeckDbContext> _dbFactory;
	private readonly IDatabaseWriteCoordinator _databaseWriteCoordinator;
	private readonly SearchDefinitionsConfigModel _searchDefinitions;
	private readonly DisplayItemsConfigModel _displayItems;
	private readonly ReactiveProperty<IReadOnlyList<CustomPropertyDefinition>> _definitions;

	/// <summary>
	/// <see cref="CustomPropertiesManager"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="dbFactory">データベースコンテキストファクトリー</param>
	/// <param name="databaseWriteCoordinator">データベース書き込み直列化サービス</param>
	/// <param name="searchDefinitions">並べ替え条件の設定。プロパティを削除したときに取り除く</param>
	/// <param name="displayItems">表示する項目の設定。プロパティを削除したときに取り除く</param>
	public CustomPropertiesManager(
		IDbContextFactory<MediaDeckDbContext> dbFactory,
		IDatabaseWriteCoordinator databaseWriteCoordinator,
		SearchDefinitionsConfigModel searchDefinitions,
		DisplayItemsConfigModel displayItems) {
		this._dbFactory = dbFactory;
		this._databaseWriteCoordinator = databaseWriteCoordinator;
		this._searchDefinitions = searchDefinitions;
		this._displayItems = displayItems;
		this._definitions = new ReactiveProperty<IReadOnlyList<CustomPropertyDefinition>>([]).AddTo(this.CompositeDisposable);
		this.Definitions = this._definitions;
	}

	/// <summary>
	/// カスタムプロパティの設定（並び順）。設定を変えるたびに、新しい一覧に置き換わる
	/// </summary>
	public ReadOnlyReactiveProperty<IReadOnlyList<CustomPropertyDefinition>> Definitions {
		get;
	}

	/// <summary>
	/// DB から設定を読み込みます。
	/// </summary>
	/// <returns>読み込みが終わると完了するタスク</returns>
	public async Task InitializeAsync() {
		await using var db = await this._dbFactory.CreateDbContextAsync();
		this._definitions.Value = await ReadDefinitionsAsync(db, CancellationToken.None);
	}

	/// <summary>
	/// ID でカスタムプロパティを探します。
	/// </summary>
	/// <param name="customPropertyId">カスタムプロパティID</param>
	/// <returns>カスタムプロパティの設定。見つからない場合は <c>null</c></returns>
	public CustomPropertyDefinition? Find(int? customPropertyId) {
		return this.Definitions.CurrentValue.FirstOrDefault(x => x.Id == customPropertyId);
	}

	/// <summary>
	/// 名前がカスタムプロパティに使えるかを調べます。前後の空白は無視し、英字の大文字と小文字は区別しません。
	/// </summary>
	/// <param name="name">名前</param>
	/// <param name="selfId">名前を変えるカスタムプロパティの ID。新しく作る場合は <c>null</c></param>
	/// <returns>調べた結果</returns>
	public CustomPropertyNameValidationResult ValidateName(string? name, int? selfId = null) {
		return Validate(name, this.Definitions.CurrentValue.Where(x => x.Id != selfId).Select(x => x.Name));
	}

	/// <summary>
	/// 名前が選択肢に使えるかを調べます。前後の空白は無視し、英字の大文字と小文字は区別しません。
	/// </summary>
	/// <param name="customPropertyId">カスタムプロパティID</param>
	/// <param name="name">名前</param>
	/// <param name="selfId">名前を変える選択肢の ID。新しく作る場合は <c>null</c></param>
	/// <returns>調べた結果</returns>
	public CustomPropertyNameValidationResult ValidateChoiceName(int customPropertyId, string? name, int? selfId = null) {
		var choices = this.Find(customPropertyId)?.Choices ?? [];
		return Validate(name, choices.Where(x => x.Id != selfId).Select(x => x.Name));
	}

	/// <summary>
	/// まだ使われていない名前を作ります。使われている場合は、うしろに番号を付けます。
	/// </summary>
	/// <param name="baseName">元にする名前</param>
	/// <param name="usedNames">使われている名前</param>
	/// <returns>使われていない名前</returns>
	public static string CreateUniqueName(string baseName, IEnumerable<string> usedNames) {
		var used = usedNames.ToHashSet(SqliteNoCaseComparer.Instance);
		if (!used.Contains(baseName)) {
			return baseName;
		}
		for (var number = 2; ; number++) {
			var candidate = $"{baseName} ({number})";
			if (!used.Contains(candidate)) {
				return candidate;
			}
		}
	}

	/// <summary>
	/// カスタムプロパティを末尾に追加します。
	/// </summary>
	/// <param name="name">名前</param>
	/// <param name="valueType">値の種類</param>
	/// <returns>追加したカスタムプロパティ。使えない名前の場合は <c>null</c></returns>
	public async Task<CustomPropertyDefinition?> AddAsync(string name, CustomPropertyValueType valueType) {
		if (this.ValidateName(name) != CustomPropertyNameValidationResult.Valid) {
			return null;
		}
		var isFirst = this.Definitions.CurrentValue.Count == 0;
		var entity = new CustomProperty {
			PropertyName = name.Trim(),
			ValueType = valueType,
			Choices = [],
			MediaItemCustomProperties = [],
		};
		await this.UpdateAsync(
			async (db, ct) => {
				entity.SortOrder = ((await db.CustomProperties.MaxAsync(x => (int?)x.SortOrder, ct)) ?? -1) + 1;
				db.CustomProperties.Add(entity);
				return true;
			},
			isFirst ? this.EnsureDetailPaneItem : null);
		return this.Find(entity.CustomPropertyId);
	}

	/// <summary>
	/// 名前を変えます。
	/// </summary>
	/// <param name="customPropertyId">カスタムプロパティID</param>
	/// <param name="name">新しい名前</param>
	/// <returns>名前を調べた結果。使えない名前の場合は変えない</returns>
	public async Task<CustomPropertyNameValidationResult> RenameAsync(int customPropertyId, string name) {
		var result = this.ValidateName(name, customPropertyId);
		if (result == CustomPropertyNameValidationResult.Valid) {
			await this.UpdatePropertyAsync(customPropertyId, x => x.PropertyName = name.Trim());
		}
		return result;
	}

	/// <summary>
	/// 値の種類を変えます。値の入っているファイルがある場合は、入れた値が失われないよう変えません。
	/// 選択肢と数値の範囲は、間違えて変えてもすぐ戻せるように残しておきます。残っていても、ほかの種類では使いません。
	/// </summary>
	/// <param name="customPropertyId">カスタムプロパティID</param>
	/// <param name="valueType">新しい種類</param>
	/// <returns>変えた場合は <c>true</c></returns>
	public Task<bool> SetValueTypeAsync(int customPropertyId, CustomPropertyValueType valueType) {
		return this.UpdateAsync(async (db, ct) => {
			if (await db.MediaItemCustomProperties.AnyAsync(x => x.CustomPropertyId == customPropertyId, ct)
				|| await db.CustomProperties.FirstOrDefaultAsync(x => x.CustomPropertyId == customPropertyId, ct) is not { } entity) {
				return false;
			}
			entity.ValueType = valueType;
			entity.IsArray &= CustomPropertyDefinition.CanBeArray(valueType);
			return true;
		});
	}

	/// <summary>
	/// 1 つのファイルに複数の値を入れられるかを変えます。2 つ以上の値が入ったファイルがある間は、できないようには変えません。
	/// </summary>
	/// <param name="customPropertyId">カスタムプロパティID</param>
	/// <param name="isArray">複数の値を入れられるか否か</param>
	/// <returns>変えた場合は <c>true</c></returns>
	public Task<bool> SetIsArrayAsync(int customPropertyId, bool isArray) {
		return this.UpdateAsync(async (db, ct) => {
			if (await db.CustomProperties.FirstOrDefaultAsync(x => x.CustomPropertyId == customPropertyId, ct) is not { } entity) {
				return false;
			}
			if (isArray
				? !CustomPropertyDefinition.CanBeArray(entity.ValueType)
				: await QueryMultipleValueFiles(db, customPropertyId).AnyAsync(ct)) {
				return false;
			}
			entity.IsArray = isArray;
			return true;
		});
	}

	/// <summary>
	/// 数値の範囲を変えます。すでに入っている値は、範囲の外になっても変えません。
	/// </summary>
	/// <param name="customPropertyId">カスタムプロパティID</param>
	/// <param name="minValue">最小。制限しない場合は <c>null</c></param>
	/// <param name="maxValue">最大。制限しない場合は <c>null</c></param>
	/// <returns>変えた場合は <c>true</c>。最小が最大より大きい場合は変えない</returns>
	public async Task<bool> SetRangeAsync(int customPropertyId, double? minValue, double? maxValue) {
		if (minValue > maxValue) {
			return false;
		}
		return await this.UpdatePropertyAsync(customPropertyId, x => {
			x.MinValue = minValue;
			x.MaxValue = maxValue;
		});
	}

	/// <summary>
	/// 値がなくても入力欄を表示するメディアの種類を、1 つ変えます。
	/// </summary>
	/// <param name="customPropertyId">カスタムプロパティID</param>
	/// <param name="mediaType">メディアの種類</param>
	/// <param name="alwaysShowsInput">値がなくても入力欄を表示するか否か</param>
	/// <returns>変えた場合は <c>true</c>。すでに削除されている場合は <c>false</c></returns>
	public Task<bool> SetInputMediaTypeAsync(int customPropertyId, MediaType mediaType, bool alwaysShowsInput) {
		var flag = CustomPropertyMediaTypeHelper.ToFlag(mediaType);
		return this.UpdatePropertyAsync(customPropertyId, x => x.InputMediaTypes = alwaysShowsInput ? x.InputMediaTypes | flag : x.InputMediaTypes & ~flag);
	}

	/// <summary>
	/// 値を入れられるメディアの種類を、1 つ変えます。入れられなくした種類のファイルに入っている値と、入力欄をいつも表示する種類の設定は、そのまま残します。
	/// </summary>
	/// <param name="customPropertyId">カスタムプロパティID</param>
	/// <param name="mediaType">メディアの種類</param>
	/// <param name="isAvailable">値を入れられるか否か</param>
	/// <returns>変えた場合は <c>true</c>。すでに削除されている場合は <c>false</c></returns>
	public Task<bool> SetAvailableMediaTypeAsync(int customPropertyId, MediaType mediaType, bool isAvailable) {
		var flag = CustomPropertyMediaTypeHelper.ToFlag(mediaType);
		return this.UpdatePropertyAsync(customPropertyId, x => x.UnavailableMediaTypes = isAvailable ? x.UnavailableMediaTypes & ~flag : x.UnavailableMediaTypes | flag);
	}

	/// <summary>
	/// カスタムプロパティの並び順を変えます。
	/// </summary>
	/// <param name="customPropertyId">カスタムプロパティID</param>
	/// <param name="newIndex">新しい位置</param>
	/// <returns>保存が終わると完了するタスク</returns>
	public Task MoveAsync(int customPropertyId, int newIndex) {
		return this.UpdateAsync(async (db, ct) => {
			var entities = await db.CustomProperties.OrderBy(x => x.SortOrder).ThenBy(x => x.CustomPropertyId).ToListAsync(ct);
			return Move(entities, entities.FindIndex(x => x.CustomPropertyId == customPropertyId), newIndex, (x, order) => x.SortOrder = order);
		});
	}

	/// <summary>
	/// カスタムプロパティを削除します。ファイルに入れた値も消え、並べ替えと表示する項目からも取り除きます。
	/// </summary>
	/// <param name="customPropertyId">カスタムプロパティID</param>
	/// <returns>削除が終わると完了するタスク</returns>
	public Task DeleteAsync(int customPropertyId) {
		return this.UpdateAsync(
			async (db, ct) => await db.CustomProperties.Where(x => x.CustomPropertyId == customPropertyId).ExecuteDeleteAsync(ct) > 0,
			() => this.RemoveFromSettings(customPropertyId));
	}

	/// <summary>
	/// 選択肢を末尾に追加します。
	/// </summary>
	/// <param name="customPropertyId">カスタムプロパティID</param>
	/// <param name="name">選択肢の名前</param>
	/// <returns>追加した選択肢。使えない名前の場合は <c>null</c></returns>
	public async Task<CustomPropertyChoiceDefinition?> AddChoiceAsync(int customPropertyId, string name) {
		if (this.ValidateChoiceName(customPropertyId, name) != CustomPropertyNameValidationResult.Valid) {
			return null;
		}
		var entity = new CustomPropertyChoice {
			CustomPropertyId = customPropertyId,
			ChoiceName = name.Trim(),
		};
		await this.UpdateAsync(async (db, ct) => {
			if (!await db.CustomProperties.AnyAsync(x => x.CustomPropertyId == customPropertyId, ct)) {
				return false;
			}
			var maxOrder = await db.CustomPropertyChoices.Where(x => x.CustomPropertyId == customPropertyId).MaxAsync(x => (int?)x.SortOrder, ct);
			entity.SortOrder = (maxOrder ?? -1) + 1;
			db.CustomPropertyChoices.Add(entity);
			return true;
		});
		return this.Find(customPropertyId)?.FindChoice(entity.CustomPropertyChoiceId);
	}

	/// <summary>
	/// 選択肢の名前を変えます。選んだファイルには、そのまま付いたままになります。
	/// </summary>
	/// <param name="customPropertyId">カスタムプロパティID</param>
	/// <param name="choiceId">選択肢ID</param>
	/// <param name="name">新しい名前</param>
	/// <returns>名前を調べた結果。使えない名前の場合は変えない</returns>
	public async Task<CustomPropertyNameValidationResult> RenameChoiceAsync(int customPropertyId, int choiceId, string name) {
		var result = this.ValidateChoiceName(customPropertyId, name, choiceId);
		if (result == CustomPropertyNameValidationResult.Valid) {
			await this.UpdateAsync(async (db, ct) => {
				if (await db.CustomPropertyChoices.FirstOrDefaultAsync(x => x.CustomPropertyChoiceId == choiceId, ct) is not { } entity) {
					return false;
				}
				entity.ChoiceName = name.Trim();
				return true;
			});
		}
		return result;
	}

	/// <summary>
	/// 選択肢の並び順を変えます。
	/// </summary>
	/// <param name="customPropertyId">カスタムプロパティID</param>
	/// <param name="choiceId">選択肢ID</param>
	/// <param name="newIndex">新しい位置</param>
	/// <returns>保存が終わると完了するタスク</returns>
	public Task MoveChoiceAsync(int customPropertyId, int choiceId, int newIndex) {
		return this.UpdateAsync(async (db, ct) => {
			var entities = await db.CustomPropertyChoices
				.Where(x => x.CustomPropertyId == customPropertyId)
				.OrderBy(x => x.SortOrder)
				.ThenBy(x => x.CustomPropertyChoiceId)
				.ToListAsync(ct);
			return Move(entities, entities.FindIndex(x => x.CustomPropertyChoiceId == choiceId), newIndex, (x, order) => x.SortOrder = order);
		});
	}

	/// <summary>
	/// 選択肢を削除します。選んだファイルからも外れます。
	/// </summary>
	/// <param name="choiceId">選択肢ID</param>
	/// <returns>削除が終わると完了するタスク</returns>
	public Task DeleteChoiceAsync(int choiceId) {
		return this.UpdateAsync(async (db, ct) =>
			await db.CustomPropertyChoices.Where(x => x.CustomPropertyChoiceId == choiceId).ExecuteDeleteAsync(ct) > 0);
	}

	/// <summary>
	/// 値が入っているファイルの件数を数えます。
	/// </summary>
	/// <param name="customPropertyId">カスタムプロパティID</param>
	/// <param name="cancellationToken">キャンセルトークン</param>
	/// <returns>値が入っているファイルの件数</returns>
	public Task<CustomPropertyUsage> GetUsageAsync(int customPropertyId, CancellationToken cancellationToken = default) {
		// SQLite の非同期メソッドは呼び出したスレッドで最後まで実行されるため、UI スレッドを止めないよう別スレッドで読む
		return Task.Run(
			async () => {
				await using var db = await this._dbFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
				var values = db.MediaItemCustomProperties.AsNoTracking().Where(x => x.CustomPropertyId == customPropertyId);
				var fileCount = await values.Select(x => x.MediaItemId).Distinct().CountAsync(cancellationToken).ConfigureAwait(false);
				var multipleCount = await QueryMultipleValueFiles(db, customPropertyId).CountAsync(cancellationToken).ConfigureAwait(false);
				var choiceCounts = await values
					.Where(x => x.CustomPropertyChoiceId != null)
					.GroupBy(x => x.CustomPropertyChoiceId!.Value)
					.Select(x => new { ChoiceId = x.Key, Count = x.Count() })
					.ToDictionaryAsync(x => x.ChoiceId, x => x.Count, cancellationToken)
					.ConfigureAwait(false);
				return new CustomPropertyUsage(fileCount, multipleCount, choiceCounts);
			},
			cancellationToken);
	}

	/// <summary>
	/// 名前が使えるかを調べます。
	/// </summary>
	/// <param name="name">名前</param>
	/// <param name="usedNames">使われている名前</param>
	/// <returns>調べた結果</returns>
	private static CustomPropertyNameValidationResult Validate(string? name, IEnumerable<string> usedNames) {
		var normalizedName = name?.Trim() ?? string.Empty;
		if (normalizedName.Length == 0) {
			return CustomPropertyNameValidationResult.Empty;
		}
		return usedNames.Contains(normalizedName, SqliteNoCaseComparer.Instance)
			? CustomPropertyNameValidationResult.Duplicate
			: CustomPropertyNameValidationResult.Valid;
	}

	/// <summary>
	/// 2 つ以上の値が入っているファイルを調べるクエリを作成します。
	/// </summary>
	/// <param name="db">データベースコンテキスト</param>
	/// <param name="customPropertyId">カスタムプロパティID</param>
	/// <returns>ファイルの ID のクエリ</returns>
	private static IQueryable<long> QueryMultipleValueFiles(MediaDeckDbContext db, int customPropertyId) {
		return db.MediaItemCustomProperties
			.Where(x => x.CustomPropertyId == customPropertyId)
			.GroupBy(x => x.MediaItemId)
			.Where(x => x.Count() > 1)
			.Select(x => x.Key);
	}

	/// <summary>
	/// 並び順を変えて、先頭から番号を振り直します。
	/// </summary>
	/// <typeparam name="T">並べるものの型</typeparam>
	/// <param name="items">並び順に並べたもの</param>
	/// <param name="oldIndex">動かすものの今の位置</param>
	/// <param name="newIndex">新しい位置</param>
	/// <param name="setOrder">番号を設定する処理</param>
	/// <returns>並び順を変えた場合は <c>true</c></returns>
	private static bool Move<T>(List<T> items, int oldIndex, int newIndex, Action<T, int> setOrder) {
		if (oldIndex < 0 || newIndex < 0 || newIndex >= items.Count || oldIndex == newIndex) {
			return false;
		}
		var item = items[oldIndex];
		items.RemoveAt(oldIndex);
		items.Insert(newIndex, item);
		foreach (var (index, x) in items.Index()) {
			setOrder(x, index);
		}
		return true;
	}

	/// <summary>
	/// DB から設定を読みます。
	/// </summary>
	/// <param name="db">データベースコンテキスト</param>
	/// <param name="cancellationToken">キャンセルトークン</param>
	/// <returns>カスタムプロパティの設定（並び順）</returns>
	private static async Task<IReadOnlyList<CustomPropertyDefinition>> ReadDefinitionsAsync(MediaDeckDbContext db, CancellationToken cancellationToken) {
		var entities = await db.CustomProperties
			.AsNoTracking()
			.Include(x => x.Choices)
			.OrderBy(x => x.SortOrder)
			.ThenBy(x => x.CustomPropertyId)
			.ToArrayAsync(cancellationToken);
		return [.. entities.Select(CustomPropertyDefinition.FromEntity)];
	}

	/// <summary>
	/// 1 つのカスタムプロパティの設定を変えて保存します。
	/// </summary>
	/// <param name="customPropertyId">カスタムプロパティID</param>
	/// <param name="change">レコードを変更する処理</param>
	/// <returns>変えた場合は <c>true</c>。すでに削除されている場合は <c>false</c></returns>
	private Task<bool> UpdatePropertyAsync(int customPropertyId, Action<CustomProperty> change) {
		return this.UpdateAsync(async (db, ct) => {
			if (await db.CustomProperties.FirstOrDefaultAsync(x => x.CustomPropertyId == customPropertyId, ct) is not { } entity) {
				return false;
			}
			change(entity);
			return true;
		});
	}

	/// <summary>
	/// DB の設定を変えて保存し、<see cref="Definitions"/> を新しい内容に置き換えます。
	/// </summary>
	/// <param name="change">DB を変更する処理。変更した場合は <c>true</c> を返す</param>
	/// <param name="beforePublish">変更したあと、新しい内容を知らせる前に行う処理</param>
	/// <returns>変更した場合は <c>true</c></returns>
	private async Task<bool> UpdateAsync(Func<MediaDeckDbContext, CancellationToken, Task<bool>> change, Action? beforePublish = null) {
		// SQLite の非同期メソッドは呼び出したスレッドで最後まで実行されるため、UI スレッドを止めないよう別スレッドで保存する。
		// 書き込みの受け付けは、呼び出しから戻る前に済ませる（続けて変えた順に保存し、アプリの終了時も書き終わるまで待つため）。
		// 変更の通知は画面が直接受け取るので、保存のあとは呼び出し元のコンテキストに戻る
		var definitions = await this._databaseWriteCoordinator.ExecuteAsync(ct => Task.Run(
			async () => {
				await using var db = await this._dbFactory.CreateDbContextAsync(ct).ConfigureAwait(false);
				await using var transaction = await db.Database.BeginTransactionAsync(ct).ConfigureAwait(false);
				if (!await change(db, ct).ConfigureAwait(false)) {
					return null;
				}
				await db.SaveChangesAsync(ct).ConfigureAwait(false);
				await transaction.CommitAsync(ct).ConfigureAwait(false);
				return await ReadDefinitionsAsync(db, ct).ConfigureAwait(false);
			},
			ct));
		if (definitions is null) {
			return false;
		}
		beforePublish?.Invoke();
		this._definitions.Value = definitions;
		return true;
	}

	/// <summary>
	/// 詳細ペインの並びを変えていて、カスタムプロパティの欄がない場合に、最後（タグの上）へ足します。
	/// 値を入れる場所が見つからなくなるのを防ぐため、最初のカスタムプロパティを作ったときに 1 回だけ行います。
	/// </summary>
	private void EnsureDetailPaneItem() {
		if (this._displayItems.DetailPaneItems.Value is not { } items || items.Any(x => x?.Item == DisplayItemIds.CustomProperties)) {
			return;
		}
		this._displayItems.DetailPaneItems.Value = [
			.. items.Where(x => x?.Item != DisplayItemIds.Tags),
			new DisplayItemEntry(DisplayItemIds.CustomProperties),
			.. items.Where(x => x?.Item == DisplayItemIds.Tags),
		];
	}

	/// <summary>
	/// 並べ替え条件と表示する項目から、削除したカスタムプロパティを取り除きます。
	/// </summary>
	/// <param name="customPropertyId">削除したカスタムプロパティの ID</param>
	private void RemoveFromSettings(int customPropertyId) {
		foreach (var condition in this._searchDefinitions.SortConditions) {
			for (var i = condition.SortItemObjects.Count - 1; i >= 0; i--) {
				if (condition.SortItemObjects[i] is { SortItemKey: SortItemKey.CustomProperty } item && item.CustomPropertyId == customPropertyId) {
					condition.SortItemObjects.RemoveAt(i);
				}
			}
		}

		var itemId = DisplayItemIds.CreateCustomPropertyItemId(customPropertyId);
		if (this._displayItems.OverlayItems.Value is { } overlayItems && overlayItems.Any(x => x?.Item == itemId)) {
			this._displayItems.OverlayItems.Value = [.. overlayItems.Where(x => x?.Item != itemId)];
		}
		if (this._displayItems.InfoRows.Value is { } infoRows && infoRows.Any(row => row?.Any(x => x?.Item == itemId) == true)) {
			this._displayItems.InfoRows.Value = [
				.. infoRows
					.Select(row => (row ?? []).Where(x => x?.Item != itemId).ToArray())
					.Where(row => row.Length > 0),
			];
		}
		if (this._displayItems.ToolTipItems.Value is { } toolTipItems && toolTipItems.Any(x => x?.Item == itemId)) {
			this._displayItems.ToolTipItems.Value = [.. toolTipItems.Where(x => x?.Item != itemId)];
		}
		if (this._displayItems.StatusBarItems.Value is { } statusBarItems && statusBarItems.Any(x => x?.Item == itemId)) {
			this._displayItems.StatusBarItems.Value = [.. statusBarItems.Where(x => x?.Item != itemId)];
		}
	}
}