using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces.Files;
using MediaDeck.Composition.Objects;
using MediaDeck.Core.Models.CustomProperties;
using MediaDeck.Core.Models.Files.SearchConditions;
using Microsoft.EntityFrameworkCore;
using Shouldly;

namespace MediaDeck.Core.Tests.Models.CustomProperties;

/// <summary>
/// <see cref="CustomPropertySearch"/> と <see cref="CustomPropertySearchCondition"/> の単体テスト。
/// </summary>
[Collection(FileNotificationsCollection.Name)]
public sealed class CustomPropertySearchTests : IDisposable {
	private readonly SqliteTestDbFactory _dbFactory = new();
	private readonly CustomPropertiesManager _manager;
	private readonly CustomPropertyValueEditor _editor;

	/// <summary>
	/// <see cref="CustomPropertySearchTests"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	public CustomPropertySearchTests() {
		this._manager = TestCustomProperties.CreateManager(this._dbFactory);
		this._editor = TestCustomProperties.CreateEditor(this._dbFactory);
	}

	/// <inheritdoc />
	public void Dispose() {
		this._manager.Dispose();
		this._dbFactory.Dispose();
	}

	/// <summary>
	/// 数値は文字の順ではなく数の大小で比べ、値の入っていないファイルは「値が入っていない」だけに一致することを検証します。
	/// </summary>
	[Fact]
	public async Task Number_ComparesByValue() {
		await this.SeedAsync(4);
		var price = await TestCustomProperties.AddPropertyAsync(this._manager, "価格", CustomPropertyValueType.Number);
		await this._editor.SetAsync([1], price.Id, CustomPropertyValue.FromNumber(9));
		await this._editor.SetAsync([2], price.Id, CustomPropertyValue.FromNumber(10));
		await this._editor.SetAsync([3], price.Id, CustomPropertyValue.FromNumber(1000.5));
		var ten = CustomPropertySearch.Serialize(CustomPropertyValue.FromNumber(10));

		(await this.SearchAsync(price, CustomPropertySearchOperator.GreaterThan, ten)).ShouldBe([3]);
		(await this.SearchAsync(price, CustomPropertySearchOperator.GreaterThanOrEqual, ten)).ShouldBe([2, 3]);
		(await this.SearchAsync(price, CustomPropertySearchOperator.Equal, ten)).ShouldBe([2]);
		(await this.SearchAsync(price, CustomPropertySearchOperator.LessThanOrEqual, ten)).ShouldBe([1, 2]);
		(await this.SearchAsync(price, CustomPropertySearchOperator.LessThan, ten)).ShouldBe([1]);
		(await this.SearchAsync(price, CustomPropertySearchOperator.HasValue)).ShouldBe([1, 2, 3]);
		(await this.SearchAsync(price, CustomPropertySearchOperator.HasNoValue)).ShouldBe([4]);
		(await this.SearchAsync(price, CustomPropertySearchOperator.Equal, ten, isExcluded: true)).ShouldBe([1, 3, 4]);
	}

	/// <summary>
	/// 「値がない」は、値を入れられない種類のファイルには一致せず、除外の条件では「値がある」と同じ意味になることを検証します。
	/// </summary>
	[Fact]
	public async Task HasNoValue_SkipsUnavailableMediaTypes() {
		await this.SeedAsync(4);
		await using (var db = await this._dbFactory.CreateDbContextAsync()) {
			await db.MediaItems.Where(x => x.MediaItemId >= 3).ExecuteUpdateAsync(s => s.SetProperty(x => x.MediaType, MediaType.Video));
		}
		var price = await TestCustomProperties.AddPropertyAsync(this._manager, "価格", CustomPropertyValueType.Number);
		await this._editor.SetAsync([1, 3], price.Id, CustomPropertyValue.FromNumber(9));
		(await this.SearchAsync(price, CustomPropertySearchOperator.HasNoValue)).ShouldBe([2, 4]);

		await this._manager.SetAvailableMediaTypeAsync(price.Id, MediaType.Video, false);

		(await this.SearchAsync(price, CustomPropertySearchOperator.HasNoValue)).ShouldBe([2]);
		(await this.SearchAsync(price, CustomPropertySearchOperator.HasNoValue, isExcluded: true)).ShouldBe([1, 3]);
		// 残っている値は、これまでどおり検索できる
		(await this.SearchAsync(price, CustomPropertySearchOperator.HasValue)).ShouldBe([1, 3]);
	}

	/// <summary>
	/// 文字は英字の大文字小文字を区別せず、記号をそのままの文字として探し、複数の値のどれか 1 つが合えば一致することを検証します。
	/// </summary>
	[Fact]
	public async Task Text_MatchesAnyValue() {
		await this.SeedAsync(3);
		var author = await TestCustomProperties.AddPropertyAsync(this._manager, "作者", CustomPropertyValueType.Text, isArray: true);
		await this._editor.AddAsync([1], author.Id, CustomPropertyValue.FromText("Alice Smith"));
		await this._editor.AddAsync([1], author.Id, CustomPropertyValue.FromText("山田"));
		await this._editor.AddAsync([2], author.Id, CustomPropertyValue.FromText("100%"));

		(await this.SearchAsync(author, CustomPropertySearchOperator.Contains, "SMITH")).ShouldBe([1]);
		(await this.SearchAsync(author, CustomPropertySearchOperator.Contains, "山")).ShouldBe([1]);
		(await this.SearchAsync(author, CustomPropertySearchOperator.Contains, "%")).ShouldBe([2]);
		(await this.SearchAsync(author, CustomPropertySearchOperator.Equal, "alice smith")).ShouldBe([1]);
		(await this.SearchAsync(author, CustomPropertySearchOperator.Equal, "alice")).ShouldBeEmpty();
	}

	/// <summary>
	/// 日付の前後、はい・いいえ、選択肢で検索できることを検証します。
	/// </summary>
	[Fact]
	public async Task DateBooleanAndChoice_Match() {
		await this.SeedAsync(3);
		var date = await TestCustomProperties.AddPropertyAsync(this._manager, "購入日", CustomPropertyValueType.Date);
		var edited = await TestCustomProperties.AddPropertyAsync(this._manager, "編集済み", CustomPropertyValueType.Boolean);
		var purpose = await TestCustomProperties.AddPropertyAsync(this._manager, "用途", CustomPropertyValueType.Choice, isArray: true, "壁紙", "印刷");
		await this._editor.SetAsync([1], date.Id, CustomPropertyValue.FromDate(new DateOnly(2025, 12, 31)));
		await this._editor.SetAsync([2], date.Id, CustomPropertyValue.FromDate(new DateOnly(2026, 1, 1)));
		await this._editor.SetAsync([1], edited.Id, CustomPropertyValue.FromBoolean(true));
		await this._editor.SetAsync([2], edited.Id, CustomPropertyValue.FromBoolean(false));
		await this._editor.AddAsync([1, 2], purpose.Id, CustomPropertyValue.FromChoice(purpose.Choices[0].Id));
		await this._editor.AddAsync([2], purpose.Id, CustomPropertyValue.FromChoice(purpose.Choices[1].Id));

		(await this.SearchAsync(date, CustomPropertySearchOperator.GreaterThanOrEqual, "2026-01-01")).ShouldBe([2]);
		(await this.SearchAsync(date, CustomPropertySearchOperator.LessThan, "2026-01-01")).ShouldBe([1]);
		(await this.SearchAsync(edited, CustomPropertySearchOperator.Equal, CustomPropertySearch.Serialize(CustomPropertyValue.FromBoolean(false)))).ShouldBe([2]);
		(await this.SearchAsync(purpose, CustomPropertySearchOperator.Equal, CustomPropertySearch.Serialize(CustomPropertyValue.FromChoice(purpose.Choices[1].Id)))).ShouldBe([2]);
	}

	/// <summary>
	/// 検索欄には、名前と比較の内容を表示し、比較を決める前の候補は「カスタム」を付けて作り付けのプロパティと見分けられることを検証します。
	/// </summary>
	[Fact]
	public async Task Display_ShowsNameAndComparison() {
		var price = await TestCustomProperties.AddPropertyAsync(this._manager, "価格", CustomPropertyValueType.Number);
		var purpose = await TestCustomProperties.AddPropertyAsync(this._manager, "用途", CustomPropertyValueType.Choice, false, "壁紙");
		var stub = new CustomPropertySearchCondition(this._manager) { CustomPropertyId = price.Id };

		Describe(stub).ShouldBe(("SearchToken_Kind_CustomProperty", "価格"));
		Describe(stub.Configure(CustomPropertySearchOperator.GreaterThanOrEqual, "800")).ShouldBe(("価格", "≥ 800"));
		Describe(stub.Configure(CustomPropertySearchOperator.HasNoValue, string.Empty)).ShouldBe(("価格", "SearchToken_HasNoValue"));
		var wallpaper = new CustomPropertySearchCondition(this._manager) { CustomPropertyId = purpose.Id }
			.Configure(CustomPropertySearchOperator.Equal, CustomPropertySearch.Serialize(CustomPropertyValue.FromChoice(purpose.Choices[0].Id)));
		Describe(wallpaper).ShouldBe(("用途", "= 壁紙"));

		// スマートアルバムには、削除したプロパティの条件が残ることがある
		await this._manager.DeleteAsync(price.Id);
		Describe(stub.Configure(CustomPropertySearchOperator.Equal, "800")).ShouldBe(($"#{price.Id}", "= 800"));

		static (string, string) Describe(ISearchCondition condition) {
			var display = SearchConditionDisplayHelper.Format(condition, new StubStringProvider());
			return (display.KindName, display.Value);
		}
	}

	/// <summary>
	/// プロパティや選択肢が削除された条件は何にも一致せず（除外の条件なら何も除外せず）、検索欄からは取り除けることを検証します。
	/// </summary>
	[Fact]
	public async Task DeletedDefinition_MatchesNothing() {
		await this.SeedAsync(2);
		var purpose = await TestCustomProperties.AddPropertyAsync(this._manager, "用途", CustomPropertyValueType.Choice, isArray: true, "壁紙", "印刷");
		await this._editor.AddAsync([1], purpose.Id, CustomPropertyValue.FromChoice(purpose.Choices[0].Id));
		var wallpaper = CustomPropertySearch.Serialize(CustomPropertyValue.FromChoice(purpose.Choices[0].Id));
		var condition = this.Create(purpose, CustomPropertySearchOperator.Equal, wallpaper);
		condition.IsAvailable().ShouldBeTrue();

		await this._manager.DeleteChoiceAsync(purpose.Choices[0].Id);
		condition.IsAvailable().ShouldBeFalse();
		(await this.SearchAsync(purpose, CustomPropertySearchOperator.Equal, wallpaper)).ShouldBeEmpty();
		(await this.SearchAsync(purpose, CustomPropertySearchOperator.Equal, wallpaper, isExcluded: true)).ShouldBe([1, 2]);

		await this._manager.DeleteAsync(purpose.Id);
		(await this.SearchAsync(purpose, CustomPropertySearchOperator.HasNoValue)).ShouldBeEmpty();
		(await this.SearchAsync(purpose, CustomPropertySearchOperator.HasValue)).ShouldBeEmpty();
		var word = new WordSearchCondition { Word = "猫" };
		var conditions = new List<ISearchCondition> { condition, word };
		CustomPropertySearchCondition.RemoveUnavailable(conditions);
		conditions.ShouldHaveSingleItem().ShouldBeSameAs(word);
	}

	/// <summary>
	/// 種類に合わない演算子と、解釈できない値では検索の式を作らないことを検証します。
	/// </summary>
	[Fact]
	public async Task Build_RejectsInvalidOperatorAndValue() {
		var price = await TestCustomProperties.AddPropertyAsync(this._manager, "価格", CustomPropertyValueType.Number);
		var author = await TestCustomProperties.AddPropertyAsync(this._manager, "作者", CustomPropertyValueType.Text);
		var date = await TestCustomProperties.AddPropertyAsync(this._manager, "購入日", CustomPropertyValueType.Date);

		CustomPropertySearch.Build(price, CustomPropertySearchOperator.Contains, "1").ShouldBeNull();
		CustomPropertySearch.Build(price, CustomPropertySearchOperator.Equal, "abc").ShouldBeNull();
		CustomPropertySearch.Build(author, CustomPropertySearchOperator.GreaterThan, "a").ShouldBeNull();
		CustomPropertySearch.Build(author, CustomPropertySearchOperator.Equal, string.Empty).ShouldBeNull();
		CustomPropertySearch.Build(date, CustomPropertySearchOperator.Equal, "2026/01/01").ShouldBeNull();
		foreach (var valueType in Enum.GetValues<CustomPropertyValueType>()) {
			CustomPropertySearch.GetOperators(valueType).ShouldContain(CustomPropertySearchOperator.HasNoValue);
		}
	}

	/// <summary>
	/// 名前と「prop.」で始まる入力の両方で候補に出て、値を決めるまでは絞り込まないことを検証します。
	/// </summary>
	[Fact]
	public async Task Suggest_MatchesNameWithAndWithoutPrefix() {
		var price = await TestCustomProperties.AddPropertyAsync(this._manager, "価格", CustomPropertyValueType.Number);
		var stub = new CustomPropertySearchCondition(this._manager) { CustomPropertyId = price.Id };

		stub.IsMatchForSuggest("価").ShouldBeTrue();
		stub.IsMatchForSuggest($"{PropertySearchCondition.Prefix}価格").ShouldBeTrue();
		stub.IsMatchForSuggest("作者").ShouldBeFalse();
		stub.WherePredicate.ShouldBeNull();
		stub.IsAvailable().ShouldBeTrue();

		var configured = stub.Configure(CustomPropertySearchOperator.HasValue, string.Empty);
		configured.IsConfigured.ShouldBeTrue();
		configured.WherePredicate.ShouldNotBeNull();
		var excluded = configured.WithExcluded(true).ShouldBeOfType<CustomPropertySearchCondition>();
		excluded.IsExcluded.ShouldBeTrue();
		excluded.Operator.ShouldBe(CustomPropertySearchOperator.HasValue);
		configured.IsExcluded.ShouldBeFalse();
	}

	private Task SeedAsync(int count) {
		return TestMediaItems.SeedAsync(this._dbFactory, [.. Enumerable.Range(1, count).Select(x => TestMediaItems.Create(x))]);
	}

	private CustomPropertySearchCondition Create(CustomPropertyDefinition definition, CustomPropertySearchOperator searchOperator, string value, bool isExcluded = false) {
		return new CustomPropertySearchCondition(this._manager) {
			CustomPropertyId = definition.Id,
			Operator = searchOperator,
			Value = value,
			IsConfigured = true,
			IsExcluded = isExcluded,
		};
	}

	private async Task<long[]> SearchAsync(CustomPropertyDefinition definition, CustomPropertySearchOperator searchOperator, string value = "", bool isExcluded = false) {
		await using var db = this._dbFactory.CreateDbContext();
		return await db.MediaItems
			.Where([this.Create(definition, searchOperator, value, isExcluded)])
			.Select(x => x.MediaItemId)
			.OrderBy(x => x)
			.ToArrayAsync();
	}
}