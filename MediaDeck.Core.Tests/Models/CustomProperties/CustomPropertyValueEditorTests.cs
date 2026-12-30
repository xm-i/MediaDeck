using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Objects;
using MediaDeck.Core.Models.CustomProperties;
using MediaDeck.Core.Models.NotificationDispatcher;
using Microsoft.EntityFrameworkCore;
using R3;
using Shouldly;

namespace MediaDeck.Core.Tests.Models.CustomProperties;

/// <summary>
/// <see cref="CustomPropertyValueEditor"/> の単体テスト。
/// </summary>
[Collection(FileNotificationsCollection.Name)]
public sealed class CustomPropertyValueEditorTests : IDisposable {
	private readonly SqliteTestDbFactory _dbFactory = new();
	private readonly CustomPropertiesManager _manager;
	private readonly CustomPropertyValueEditor _sut;

	/// <summary>
	/// <see cref="CustomPropertyValueEditorTests"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	public CustomPropertyValueEditorTests() {
		this._manager = TestCustomProperties.CreateManager(this._dbFactory);
		this._sut = TestCustomProperties.CreateEditor(this._dbFactory);
	}

	/// <inheritdoc />
	public void Dispose() {
		this._manager.Dispose();
		this._dbFactory.Dispose();
	}

	/// <summary>
	/// 値を置き換え、変えたファイルすべての新しい値を 1 回で知らせることを検証します。
	/// </summary>
	[Fact]
	public async Task SetAsync_ReplacesAndNotifiesOnce() {
		await TestMediaItems.SeedAsync(this._dbFactory, TestMediaItems.Create(1), TestMediaItems.Create(2));
		var price = await TestCustomProperties.AddPropertyAsync(this._manager, "価格", CustomPropertyValueType.Number);
		var author = await TestCustomProperties.AddPropertyAsync(this._manager, "作者", CustomPropertyValueType.Text);
		await this._sut.SetAsync([1], author.Id, CustomPropertyValue.FromText("山田"));
		await this._sut.SetAsync([1], price.Id, CustomPropertyValue.FromNumber(800));
		var notified = new List<IReadOnlyDictionary<long, CustomPropertyValueSet>>();
		using var subscription = FileNotifications.CustomPropertiesUpdated.Subscribe(notified.Add);

		await this._sut.SetAsync([1, 2, 2], price.Id, CustomPropertyValue.FromNumber(1200.5));

		var values = notified.ShouldHaveSingleItem();
		values.Keys.ShouldBe([1, 2], ignoreOrder: true);
		values[1].Get(price.Id).ShouldBe([CustomPropertyValue.FromNumber(1200.5)]);
		values[1].Get(author.Id).ShouldBe([CustomPropertyValue.FromText("山田")]);
		values[2].Get(author.Id).ShouldBeEmpty();
		(await this._sut.ReadAsync([1, 2]))[2].Get(price.Id).ShouldBe([CustomPropertyValue.FromNumber(1200.5)]);
	}

	/// <summary>
	/// 足した順を保ち、同じ値（英字の大文字小文字だけが違う値も含む）が入っているファイルには足さず、指定した値だけを外せることを検証します。
	/// </summary>
	[Fact]
	public async Task AddAndRemove_KeepOrderWithoutDuplicates() {
		await TestMediaItems.SeedAsync(this._dbFactory, TestMediaItems.Create(1), TestMediaItems.Create(2));
		var author = await TestCustomProperties.AddPropertyAsync(this._manager, "作者", CustomPropertyValueType.Text, isArray: true);
		await this._sut.AddAsync([1], author.Id, CustomPropertyValue.FromText("Bob"));
		await this._sut.AddAsync([1], author.Id, CustomPropertyValue.FromText("Alice"));
		await this._sut.AddAsync([1, 2], author.Id, CustomPropertyValue.FromText("BOB"));
		await this._sut.RemoveAsync([1, 2], author.Id, CustomPropertyValue.FromText("bob"));
		await this._sut.AddAsync([1], author.Id, CustomPropertyValue.FromText("Carol"));

		var values = await this._sut.ReadAsync([1, 2]);
		values[1].Get(author.Id).Select(x => x.Text).ShouldBe(["Alice", "Carol"]);
		values[2].Get(author.Id).ShouldBeEmpty();

		await this._sut.ClearAsync([1], author.Id);
		(await this._sut.ReadAsync([1]))[1].Get(author.Id).ShouldBeEmpty();
	}

	/// <summary>
	/// 数値と選択肢も、指定した値だけを外し、近い数値や別の選択肢は残すことを検証します。
	/// </summary>
	[Fact]
	public async Task Remove_NumberAndChoice_RemovesOnlyExactValue() {
		await TestMediaItems.SeedAsync(this._dbFactory, TestMediaItems.Create(1));
		var price = await TestCustomProperties.AddPropertyAsync(this._manager, "価格", CustomPropertyValueType.Number, isArray: true);
		var purpose = await TestCustomProperties.AddPropertyAsync(this._manager, "用途", CustomPropertyValueType.Choice, isArray: true, "壁紙", "資料");
		await this._sut.AddAsync([1], price.Id, CustomPropertyValue.FromNumber(0.3));
		await this._sut.AddAsync([1], price.Id, CustomPropertyValue.FromNumber(0.1 + 0.2));
		await this._sut.AddAsync([1], purpose.Id, CustomPropertyValue.FromChoice(purpose.Choices[0].Id));
		await this._sut.AddAsync([1], purpose.Id, CustomPropertyValue.FromChoice(purpose.Choices[1].Id));

		await this._sut.RemoveAsync([1], price.Id, CustomPropertyValue.FromNumber(0.3));
		await this._sut.RemoveAsync([1], purpose.Id, CustomPropertyValue.FromChoice(purpose.Choices[0].Id));

		var values = (await this._sut.ReadAsync([1]))[1];
		values.Get(price.Id).ShouldBe([CustomPropertyValue.FromNumber(0.1 + 0.2)]);
		values.Get(purpose.Id).ShouldBe([CustomPropertyValue.FromChoice(purpose.Choices[1].Id)]);
	}

	/// <summary>
	/// 種類ごとの値が、読み直しても同じ値になることを検証します。
	/// </summary>
	[Fact]
	public async Task Values_RoundTrip() {
		await TestMediaItems.SeedAsync(this._dbFactory, TestMediaItems.Create(1));
		var date = await TestCustomProperties.AddPropertyAsync(this._manager, "購入日", CustomPropertyValueType.Date);
		var edited = await TestCustomProperties.AddPropertyAsync(this._manager, "編集済み", CustomPropertyValueType.Boolean);
		var purpose = await TestCustomProperties.AddPropertyAsync(this._manager, "用途", CustomPropertyValueType.Choice, isArray: false, "壁紙");
		await this._sut.SetAsync([1], date.Id, CustomPropertyValue.FromDate(new DateOnly(2026, 1, 15)));
		await this._sut.SetAsync([1], edited.Id, CustomPropertyValue.FromBoolean(false));
		await this._sut.SetAsync([1], purpose.Id, CustomPropertyValue.FromChoice(purpose.Choices[0].Id));

		var values = (await this._sut.ReadAsync([1]))[1];
		values.Get(date.Id).ShouldHaveSingleItem().Date.ShouldBe(new DateOnly(2026, 1, 15));
		values.Get(edited.Id).ShouldHaveSingleItem().Boolean.ShouldBe(false);
		values.Get(purpose.Id).ShouldHaveSingleItem().ChoiceId.ShouldBe(purpose.Choices[0].Id);
	}

	/// <summary>
	/// 登録を削除したファイルや、入力中に削除されたプロパティと選択肢には、例外にならず何も入れないことを検証します。
	/// </summary>
	[Fact]
	public async Task DeletedTargets_AreIgnored() {
		await TestMediaItems.SeedAsync(this._dbFactory, TestMediaItems.Create(1));
		var purpose = await TestCustomProperties.AddPropertyAsync(this._manager, "用途", CustomPropertyValueType.Choice, isArray: true, "壁紙", "印刷");
		await this._manager.DeleteChoiceAsync(purpose.Choices[0].Id);

		await this._sut.AddAsync([1], purpose.Id, CustomPropertyValue.FromChoice(purpose.Choices[0].Id));
		await this._sut.SetAsync([1], purpose.Id + 1, CustomPropertyValue.FromText("消えたプロパティ"));
		await this._sut.AddAsync([1, 99], purpose.Id, CustomPropertyValue.FromChoice(purpose.Choices[1].Id));
		await this._sut.SetAsync([], purpose.Id, CustomPropertyValue.FromChoice(purpose.Choices[1].Id));

		await using var db = this._dbFactory.CreateDbContext();
		(await db.MediaItemCustomProperties.AsNoTracking().Select(x => new { x.MediaItemId, x.CustomPropertyChoiceId }).ToArrayAsync())
			.ShouldHaveSingleItem()
			.ShouldBe(new {
				MediaItemId = 1L,
				CustomPropertyChoiceId = (int?)purpose.Choices[1].Id
			});
	}

	/// <summary>
	/// SQLite の変数の上限を超える件数のファイルにも、まとめて入れて読めることを検証します。
	/// </summary>
	[Fact]
	public async Task SetAsync_OverSqliteVariableLimit() {
		var ids = await TestMediaItems.SeedOverSqliteVariableLimitAsync(this._dbFactory);
		var price = await TestCustomProperties.AddPropertyAsync(this._manager, "価格", CustomPropertyValueType.Number);

		await this._sut.SetAsync(ids, price.Id, CustomPropertyValue.FromNumber(1));

		(await this._manager.GetUsageAsync(price.Id)).FileCount.ShouldBe(ids.Length);
	}
}