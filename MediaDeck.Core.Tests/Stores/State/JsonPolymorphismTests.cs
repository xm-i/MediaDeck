using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces.Files;
using MediaDeck.Composition.Interfaces.Tags;
using MediaDeck.Composition.Stores.State.Model;
using MediaDeck.Core.Models.Files.Filter.FilterItemObjects;
using MediaDeck.Core.Models.Files.SearchConditions;
using MediaDeck.Core.Models.Tags;
using MediaDeck.Store.SerializerContext;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using Shouldly;

namespace MediaDeck.Core.Tests.Stores.State;

public class JsonPolymorphismTests {
	private readonly IServiceProvider _serviceProvider;

	private readonly JsonSerializerOptions DefaultOptions = new JsonSerializerOptions() {
		TypeInfoResolver = StateJsonSerializerContext.Default.WithAddedModifier(global::GenJsonConfig.ForJsonConverterRegistry.ApplyPolymorphism)
	};

	private readonly Mock<ITagsManager> _tagsManagerMock = new();

	public JsonPolymorphismTests() {
		var services = new ServiceCollection();
		// 必要に応じて依存関係を登録
		services.AddTransient<AppStateModel>();
		services.AddTransient<FolderSearchCondition>();
		services.AddTransient<AlbumSearchCondition>();
		services.AddTransient<TagSearchCondition>();
		services.AddTransient<WordSearchCondition>();
		services.AddTransient<OrSeparatorSearchCondition>();
		services.AddTransient<CalendarPeriodSearchCondition>();
		services.AddTransient<TagFilterItemObject>();
		services.AddTransient<RateFilterItemObject>();
		services.AddTransient<MediaTypeFilterItemObject>();
		services.AddTransient<LocationFilterItemObject>();
		services.AddSingleton(this._tagsManagerMock.Object);
		services.AddSingleton<MediaDeck.Composition.Interfaces.IStringProvider, StubStringProvider>();
		this._serviceProvider = services.BuildServiceProvider();
	}

	[Fact]
	public void FolderSearchCondition_RoundTrip_Works() {
		// Arrange
		var condition = new FolderSearchCondition {
			FolderPath = "C:\\Test"
		};

		// Act & Assert
		this.VerifyRoundTrip<ISearchCondition, FolderSearchCondition>(condition, "folder");
	}

	[Fact]
	public void TagSearchCondition_RoundTrip_Works() {
		// Arrange
		var tag = new TagModel {
			TagId = 1,
			TagCategoryId = 1,
			TagCategory = new TagCategoryModel { TagCategoryId = 1, TagCategoryName = "Cat", Detail = "" },
			TagName = "TestTag",
			Detail = "",
			Romaji = "testtag",
			TagAliases = []
		};
		this._tagsManagerMock.Setup(x => x.FindTagById(tag.TagId)).Returns(tag);

		var condition = new TagSearchCondition(this._tagsManagerMock.Object) {
			TagId = tag.TagId
		};

		// Act & Assert
		this.VerifyRoundTrip<ISearchCondition, TagSearchCondition>(condition, "tag");
	}

	[Fact]
	public void OrSeparatorSearchCondition_RoundTrip_Works() {
		this.VerifyRoundTrip<ISearchCondition, OrSeparatorSearchCondition>(new OrSeparatorSearchCondition(), "or");
	}

	[Fact]
	public void WordSearchCondition_RoundTrip_KeepsExcluded() {
		var condition = new WordSearchCondition { Word = "cat", IsExcluded = true };

		var json = JsonSerializer.Serialize(ISearchConditionForJson.CreateJson(condition), this.DefaultOptions);
		var dto = JsonSerializer.Deserialize<ISearchConditionForJson>(json, this.DefaultOptions);
		var restored = ISearchConditionForJson.CreateModel(dto!, this._serviceProvider).ShouldBeOfType<WordSearchCondition>();

		restored.Word.ShouldBe("cat");
		restored.IsExcluded.ShouldBeTrue();
	}

	/// <summary>
	/// カレンダーの期間の条件が、省略した月・日も含めて保存・復元できることを検証します。
	/// </summary>
	[Theory]
	[InlineData(2026, 11, 15)]
	[InlineData(2026, null, null)]
	[InlineData(null, null, null)]
	public void CalendarPeriodSearchCondition_RoundTrip_KeepsPeriod(int? year, int? month, int? day) {
		var condition = new CalendarPeriodSearchCondition { Basis = CalendarDateBasis.ModifiedTime, Year = year, Month = month, Day = day, IsExcluded = true };

		var json = JsonSerializer.Serialize(ISearchConditionForJson.CreateJson(condition), this.DefaultOptions);
		json.ShouldContain("\"___Type\":\"calendarperiod\"");
		var dto = JsonSerializer.Deserialize<ISearchConditionForJson>(json, this.DefaultOptions);
		var restored = ISearchConditionForJson.CreateModel(dto!, this._serviceProvider).ShouldBeOfType<CalendarPeriodSearchCondition>();

		restored.DisplayText.ShouldBe(condition.DisplayText);
		restored.IsExcluded.ShouldBeTrue();
	}

	[Fact]
	public void TagFilterItemObject_RoundTrip_Works() {
		// Arrange
		var filter = new TagFilterItemObject {
			TagName = "testTag"
		};

		// Act & Assert
		this.VerifyRoundTrip<IFilterItemObject, TagFilterItemObject>(filter, "tagFilter");
	}

	/// <summary>
	/// タグフィルターが ID と名前の両方を保存し、復元できることを検証します。名前は、以前の版に戻しても使えるように保存します。
	/// </summary>
	[Fact]
	public void TagFilterItemObject_RoundTrip_KeepsIdAndName() {
		var filter = new TagFilterItemObject { TagId = 5, TagName = "travel", SearchType = SearchTypeInclude.Exclude };

		var json = JsonSerializer.Serialize(IFilterItemObjectForJson.CreateJson(filter), this.DefaultOptions);
		var dto = JsonSerializer.Deserialize<IFilterItemObjectForJson>(json, this.DefaultOptions);
		var restored = IFilterItemObjectForJson.CreateModel(dto!, this._serviceProvider).ShouldBeOfType<TagFilterItemObject>();

		json.ShouldContain("\"TagName\":\"travel\"");
		(restored.TagId, restored.TagName, restored.SearchType).ShouldBe((5, "travel", SearchTypeInclude.Exclude));
	}

	/// <summary>
	/// v2.0.0 以前の設定（タグの名前だけ）を読み込めることを検証します。
	/// </summary>
	[Fact]
	public void TagFilterItemObject_Deserialize_LegacyNameOnly() {
		const string json = "{\"___Type\":\"tagFilter\",\"TagName\":\"travel\",\"SearchType\":1}";

		var dto = JsonSerializer.Deserialize<IFilterItemObjectForJson>(json, this.DefaultOptions);
		var restored = IFilterItemObjectForJson.CreateModel(dto!, this._serviceProvider).ShouldBeOfType<TagFilterItemObject>();

		(restored.TagId, restored.TagName, restored.SearchType).ShouldBe((null, "travel", SearchTypeInclude.Exclude));
	}

	[Fact]
	public void RateFilterItemObject_RoundTrip_Works() {
		// Arrange
		var filter = new RateFilterItemObject();

		// Act & Assert
		this.VerifyRoundTrip<IFilterItemObject, RateFilterItemObject>(filter, "rate");
	}

	/// <summary>
	/// メディアタイプフィルターが画像・動画以外のメディアタイプも保持したまま保存・復元できることを検証します。
	/// </summary>
	[Theory]
	[InlineData(MediaType.Image)]
	[InlineData(MediaType.Video)]
	[InlineData(MediaType.Pdf)]
	[InlineData(MediaType.Archive)]
	[InlineData(MediaType.FolderGroup)]
	public void MediaTypeFilterItemObject_RoundTrip_KeepsMediaType(MediaType mediaType) {
		var filter = new MediaTypeFilterItemObject { MediaType = mediaType };

		var json = JsonSerializer.Serialize(IFilterItemObjectForJson.CreateJson(filter), this.DefaultOptions);
		json.ShouldContain("\"___Type\":\"mediaType\"");
		var dto = JsonSerializer.Deserialize<IFilterItemObjectForJson>(json, this.DefaultOptions);
		var restored = IFilterItemObjectForJson.CreateModel(dto!, this._serviceProvider).ShouldBeOfType<MediaTypeFilterItemObject>();

		restored.MediaType.ShouldBe(mediaType);
	}

	/// <summary>
	/// 画像・動画のフィルターは IsVideo も保存し、以前の版でも同じ条件として読めることを検証します。
	/// </summary>
	[Theory]
	[InlineData(MediaType.Image, "false")]
	[InlineData(MediaType.Video, "true")]
	public void MediaTypeFilterItemObject_Serialize_KeepsLegacyIsVideo(MediaType mediaType, string expectedIsVideo) {
		var filter = new MediaTypeFilterItemObject { MediaType = mediaType };

		var json = JsonSerializer.Serialize(IFilterItemObjectForJson.CreateJson(filter), this.DefaultOptions);

		json.ShouldContain($"\"IsVideo\":{expectedIsVideo}");
	}

	/// <summary>
	/// MediaType を持たない以前の版の設定（IsVideo のみ）を読み込めることを検証します。
	/// </summary>
	[Theory]
	[InlineData("true", MediaType.Video)]
	[InlineData("false", MediaType.Image)]
	public void MediaTypeFilterItemObject_Deserialize_LegacyIsVideoOnly(string isVideo, MediaType expected) {
		var json = $"{{\"___Type\":\"mediaType\",\"IsVideo\":{isVideo}}}";

		var dto = JsonSerializer.Deserialize<IFilterItemObjectForJson>(json, this.DefaultOptions);
		var restored = IFilterItemObjectForJson.CreateModel(dto!, this._serviceProvider).ShouldBeOfType<MediaTypeFilterItemObject>();

		restored.MediaType.ShouldBe(expected);
	}

	/// <summary>
	/// 座標範囲の位置情報フィルターが保存・読み込みで範囲を保つことを検証します。
	/// </summary>
	[Fact]
	public void LocationFilterItemObject_RoundTrip_KeepsRange() {
		var filter = new LocationFilterItemObject { South = -20, North = -15.5, West = 170, East = -170 };

		var json = JsonSerializer.Serialize(IFilterItemObjectForJson.CreateJson(filter), this.DefaultOptions);
		var dto = JsonSerializer.Deserialize<IFilterItemObjectForJson>(json, this.DefaultOptions);
		var restored = IFilterItemObjectForJson.CreateModel(dto!, this._serviceProvider).ShouldBeOfType<LocationFilterItemObject>();

		restored.Contains.ShouldBeNull();
		restored.South.ShouldBe(-20);
		restored.North.ShouldBe(-15.5);
		restored.West.ShouldBe(170);
		restored.East.ShouldBe(-170);
	}

	/// <summary>
	/// 以前の形式（LeftTop / RightBottom を含む）で保存された位置情報フィルターも読み込めることを検証します。
	/// </summary>
	[Fact]
	public void LocationFilterItemObject_Deserialize_LegacyJsonWithLeftTop() {
		const string json = "{\"___Type\":\"location\",\"Text\":null,\"Contains\":true,\"LeftTop\":null,\"RightBottom\":null}";

		var dto = JsonSerializer.Deserialize<IFilterItemObjectForJson>(json, this.DefaultOptions);
		var restored = IFilterItemObjectForJson.CreateModel(dto!, this._serviceProvider).ShouldBeOfType<LocationFilterItemObject>();

		restored.Contains.ShouldBe(true);
		restored.TryGetRange(out _, out _, out _, out _).ShouldBeFalse();
	}

	private void VerifyRoundTrip<TInterface, TConcrete>(TInterface original, string expectedTypeId)
		where TConcrete : TInterface {
		var options = new JsonSerializerOptions(JsonSerializerDefaults.Web) {
			WriteIndented = true
		};

		// 1. DTO への変換 (本来は StateModel 全体で行うが、ここでは個別テスト)
		// ISearchConditionForJson.CreateJson などの静的メソッドが生成されているはず
		// しかし、直接シリアライズ・デシリアライズをテストするのが確実

		string json;
		if (original is ISearchCondition sc) {
			var dto = ISearchConditionForJson.CreateJson(sc);
			json = JsonSerializer.Serialize(dto, this.DefaultOptions);
		} else if (original is IFilterItemObject fio) {
			var dto = IFilterItemObjectForJson.CreateJson(fio);
			json = JsonSerializer.Serialize(dto, this.DefaultOptions);
		} else {
			throw new ArgumentException("Unsupported type");
		}

		// JSON に識別子が含まれているか確認
		json.ShouldContain($"\"___Type\":\"{expectedTypeId}\"");

		// 2. 復元
		object? restoredDto;
		if (typeof(TInterface) == typeof(ISearchCondition)) {
			restoredDto = JsonSerializer.Deserialize<ISearchConditionForJson>(json, this.DefaultOptions);
			var restored = ISearchConditionForJson.CreateModel((ISearchConditionForJson)restoredDto!, this._serviceProvider);
			restored.ShouldBeOfType<TConcrete>();
		} else {
			restoredDto = JsonSerializer.Deserialize<IFilterItemObjectForJson>(json, this.DefaultOptions);
			var restored = IFilterItemObjectForJson.CreateModel((IFilterItemObjectForJson)restoredDto!, this._serviceProvider);
			restored.ShouldBeOfType<TConcrete>();
		}
	}
}