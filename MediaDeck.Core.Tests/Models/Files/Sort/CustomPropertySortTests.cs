using System.ComponentModel;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Objects;
using MediaDeck.Composition.Stores.State.Model.Objects;
using MediaDeck.Core.Models.CustomProperties;
using MediaDeck.Core.Models.Files.Sort;
using Microsoft.EntityFrameworkCore;
using Shouldly;

namespace MediaDeck.Core.Tests.Models.Files.Sort;

/// <summary>
/// <see cref="CustomPropertySortItem"/> の単体テスト。
/// </summary>
[Collection(FileNotificationsCollection.Name)]
public sealed class CustomPropertySortTests : IDisposable {
	private readonly SqliteTestDbFactory _dbFactory = new();
	private readonly CustomPropertiesManager _manager;
	private readonly CustomPropertyValueEditor _editor;

	/// <summary>
	/// <see cref="CustomPropertySortTests"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	public CustomPropertySortTests() {
		this._manager = TestCustomProperties.CreateManager(this._dbFactory);
		this._editor = TestCustomProperties.CreateEditor(this._dbFactory);
	}

	/// <inheritdoc />
	public void Dispose() {
		this._manager.Dispose();
		this._dbFactory.Dispose();
	}

	/// <summary>
	/// 数値の大小で並び、値のないファイルは昇順でも降順でも、全体を逆順にしても最後になることを検証します。
	/// </summary>
	[Fact]
	public async Task Number_NoValueIsAlwaysLast() {
		await this.SeedAsync(4);
		var price = await TestCustomProperties.AddPropertyAsync(this._manager, "価格", CustomPropertyValueType.Number);
		await this._editor.SetAsync([2], price.Id, CustomPropertyValue.FromNumber(1000));
		await this._editor.SetAsync([3], price.Id, CustomPropertyValue.FromNumber(9));
		await this._editor.SetAsync([4], price.Id, CustomPropertyValue.FromNumber(80));

		(await this.SortAsync(price)).ShouldBe([3, 4, 2, 1]);
		(await this.SortAsync(price, ListSortDirection.Descending)).ShouldBe([2, 4, 3, 1]);
		(await this.SortAsync(price, reverse: true)).ShouldBe([2, 4, 3, 1]);
	}

	/// <summary>
	/// 複数の値があるファイルは先頭の値で並び、文字は英字の大文字小文字を区別しないことを検証します。
	/// </summary>
	[Fact]
	public async Task Text_UsesFirstValueIgnoringCase() {
		await this.SeedAsync(3);
		var author = await TestCustomProperties.AddPropertyAsync(this._manager, "作者", CustomPropertyValueType.Text, isArray: true);
		await this._editor.AddAsync([1], author.Id, CustomPropertyValue.FromText("Charlie"));
		await this._editor.AddAsync([1], author.Id, CustomPropertyValue.FromText("Aaron"));
		await this._editor.AddAsync([2], author.Id, CustomPropertyValue.FromText("bob"));
		await this._editor.AddAsync([3], author.Id, CustomPropertyValue.FromText("Alice"));

		(await this.SortAsync(author)).ShouldBe([3, 2, 1]);
		// 先頭の値を外すと、次の値が先頭になる
		await this._editor.RemoveAsync([1], author.Id, CustomPropertyValue.FromText("Charlie"));
		(await this.SortAsync(author)).ShouldBe([1, 3, 2]);
	}

	/// <summary>
	/// 選択肢は名前ではなく並び順、日付は日付の順、はい・いいえは「いいえ」が先に並ぶことを検証します。
	/// </summary>
	[Fact]
	public async Task ChoiceDateAndBoolean_Order() {
		await this.SeedAsync(2);
		var status = await TestCustomProperties.AddPropertyAsync(this._manager, "状況", CustomPropertyValueType.Choice, isArray: false, "未着手", "作業中");
		var date = await TestCustomProperties.AddPropertyAsync(this._manager, "購入日", CustomPropertyValueType.Date);
		var edited = await TestCustomProperties.AddPropertyAsync(this._manager, "編集済み", CustomPropertyValueType.Boolean);
		await this._editor.SetAsync([1], status.Id, CustomPropertyValue.FromChoice(status.Choices[1].Id));
		await this._editor.SetAsync([2], status.Id, CustomPropertyValue.FromChoice(status.Choices[0].Id));
		await this._editor.SetAsync([1], date.Id, CustomPropertyValue.FromDate(new DateOnly(2026, 10, 1)));
		await this._editor.SetAsync([2], date.Id, CustomPropertyValue.FromDate(new DateOnly(2026, 9, 1)));
		await this._editor.SetAsync([1], edited.Id, CustomPropertyValue.FromBoolean(true));
		await this._editor.SetAsync([2], edited.Id, CustomPropertyValue.FromBoolean(false));

		(await this.SortAsync(status)).ShouldBe([2, 1]);
		(await this.SortAsync(date)).ShouldBe([2, 1]);
		(await this.SortAsync(edited)).ShouldBe([2, 1]);
		await this._manager.MoveChoiceAsync(status.Id, status.Choices[1].Id, 0);
		(await this.SortAsync(status)).ShouldBe([1, 2]);
	}

	/// <summary>
	/// 作り付けの項目の次のキーとしても、前のキーとしても使えることを検証します。
	/// </summary>
	[Fact]
	public async Task ThenBy_CombinesWithBuiltInKeys() {
		await TestMediaItems.SeedAsync(
			this._dbFactory,
			TestMediaItems.Create(1, configure: x => x.Rate = 5),
			TestMediaItems.Create(2, configure: x => x.Rate = 3),
			TestMediaItems.Create(3, configure: x => x.Rate = 5));
		var price = await TestCustomProperties.AddPropertyAsync(this._manager, "価格", CustomPropertyValueType.Number);
		await this._editor.SetAsync([1, 2], price.Id, CustomPropertyValue.FromNumber(200));
		await this._editor.SetAsync([3], price.Id, CustomPropertyValue.FromNumber(100));

		await using var db = this._dbFactory.CreateDbContext();
		ISortItem rate = SortItemFactory.Create(new SortItemObject { SortItemKey = SortItemKey.Rate, Direction = ListSortDirection.Descending });
		ISortItem byPrice = new CustomPropertySortItem(price);

		(await byPrice.ApplyThenBySort(rate.ApplySort(db.MediaItems, false), false).Select(x => x.MediaItemId).ToArrayAsync()).ShouldBe([3, 1, 2]);
		(await rate.ApplyThenBySort(byPrice.ApplySort(db.MediaItems, false), false).Select(x => x.MediaItemId).ToArrayAsync()).ShouldBe([3, 1, 2]);
	}

	private Task SeedAsync(int count) {
		return TestMediaItems.SeedAsync(this._dbFactory, [.. Enumerable.Range(1, count).Select(x => TestMediaItems.Create(x))]);
	}

	private async Task<long[]> SortAsync(CustomPropertyDefinition definition, ListSortDirection direction = ListSortDirection.Ascending, bool reverse = false) {
		await using var db = this._dbFactory.CreateDbContext();
		return await new CustomPropertySortItem(definition, direction)
			.ApplySort(db.MediaItems, reverse)
			.Select(x => x.MediaItemId)
			.ToArrayAsync();
	}
}