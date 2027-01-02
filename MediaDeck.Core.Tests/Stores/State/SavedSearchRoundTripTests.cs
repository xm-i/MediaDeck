using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using MediaDeck.Composition.Database;
using MediaDeck.Composition.Interfaces;
using MediaDeck.Composition.Interfaces.Files;
using MediaDeck.Composition.Interfaces.Tags;
using MediaDeck.Composition.Objects;
using MediaDeck.Composition.Tables;
using MediaDeck.Core.Models.Files.Filter.FilterItemObjects;
using MediaDeck.Core.Models.Files.SearchConditions;
using MediaDeck.Core.Models.Maps;
using MediaDeck.Store.SerializerContext;
using MediaDeck.Store.State;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Shouldly;

namespace MediaDeck.Core.Tests.Stores.State;

/// <summary>
/// 検索条件とフィルターが、種類を問わず保存・復元で内容を失わないことを検証するテスト。
/// </summary>
/// <remarks>
/// 対象の種類はアセンブリから集めるため、種類やプロパティを追加したときも保存の漏れを検出できる。
/// </remarks>
public sealed class SavedSearchRoundTripTests : IDisposable {
	private readonly ServiceProvider _serviceProvider;
	private readonly SearchConditionSerializer _serializer;

	/// <summary>
	/// 保存対象になる検索条件の種類
	/// </summary>
	public static TheoryData<Type> SearchConditionTypes {
		get {
			return CollectTypes<ISearchCondition>();
		}
	}

	/// <summary>
	/// 保存対象になるフィルターの種類
	/// </summary>
	public static TheoryData<Type> FilterItemTypes {
		get {
			return CollectTypes<IFilterItemObject>();
		}
	}

	/// <summary>
	/// <see cref="SavedSearchRoundTripTests"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	public SavedSearchRoundTripTests() {
		var services = new ServiceCollection();
		MediaDeck.Composition.DIRegistration.AddGeneratedServices(services);
		MediaDeck.Core.DIRegistration.AddGeneratedServices(services);
		services.AddSingleton(new Mock<ITagsManager>().Object);
		services.AddSingleton<IStringProvider, StubStringProvider>();
		services.AddSingleton(Mock.Of<IDbContextFactory<MediaDeckDbContext>>());
		this._serviceProvider = services.BuildServiceProvider();
		this._serializer = new SearchConditionSerializer(this._serviceProvider.GetRequiredService<IServiceScopeFactory>(), NullLogger<SearchConditionSerializer>.Instance);
	}

	/// <inheritdoc />
	public void Dispose() {
		this._serviceProvider.Dispose();
	}

	/// <summary>
	/// すべての種類の検索条件が、設定した値を保ったまま復元されることを検証します。
	/// </summary>
	/// <param name="type">検索条件の種類</param>
	[Theory]
	[MemberData(nameof(SearchConditionTypes))]
	public void SearchCondition_RoundTrip_KeepsAllValues(Type type) {
		var original = (ISearchCondition)this.CreateFilled(type);

		var restored = this._serializer.Deserialize(this._serializer.Serialize([original])).ShouldHaveSingleItem();

		ShouldHaveSameValues(restored, original);
	}

	/// <summary>
	/// 座標の一覧から作った住所の検索条件も、一緒に保存した条件ごと、親の住所を含めて復元されることを検証します。
	/// </summary>
	[Fact]
	public void AddressSearchCondition_CreatedFromPositions_RoundTrip_KeepsHierarchy() {
		var root = new Address([
			new Position {
				Latitude = 35,
				Longitude = 135,
				IsAcquired = true,
				Addresses = [
					new PositionAddress { Type = "country", Name = "Japan", SequenceNumber = 0 },
					new PositionAddress { Type = "city", Name = "Kyoto", SequenceNumber = 1 },
				],
			},
			new Position { Latitude = 34, Longitude = 134, Addresses = [] },
		]);
		var city = root.Children[0].Children.ShouldHaveSingleItem();
		var notAcquired = root.Children.Single(x => x.IsYet);

		var restored = this._serializer.Deserialize(this._serializer.Serialize([
			new AddressSearchCondition { Address = city },
			new AddressSearchCondition { Address = notAcquired },
			new WordSearchCondition { Word = "sea" },
		]));

		restored.Count.ShouldBe(3);
		ShouldBeSameAddress(restored[0].ShouldBeOfType<AddressSearchCondition>().Address, city);
		ShouldBeSameAddress(restored[1].ShouldBeOfType<AddressSearchCondition>().Address, notAcquired);
	}

	/// <summary>
	/// すべての種類のフィルターが、設定した値を保ったまま復元されることを検証します。
	/// </summary>
	/// <param name="type">フィルターの種類</param>
	[Theory]
	[MemberData(nameof(FilterItemTypes))]
	public void FilterItem_RoundTrip_KeepsAllValues(Type type) {
		var options = new JsonSerializerOptions {
			TypeInfoResolver = ConfigJsonSerializerContext.Default.WithAddedModifier(global::GenJsonConfig.ForJsonConverterRegistry.ApplyPolymorphism)
		};
		var original = (IFilterItemObject)this.CreateFilled(type);

		var json = JsonSerializer.Serialize(IFilterItemObjectForJson.CreateJson(original), options);
		var restored = IFilterItemObjectForJson.CreateModel(JsonSerializer.Deserialize<IFilterItemObjectForJson>(json, options)!, this._serviceProvider);

		ShouldHaveSameValues(restored, original);
	}

	/// <summary>
	/// 複数の検索条件の並び順が保存されることを検証します。OR の区切りは位置に意味がある。
	/// </summary>
	[Fact]
	public void SearchConditions_RoundTrip_KeepOrder() {
		ISearchCondition[] conditions = [
			new WordSearchCondition { Word = "sea", IsExcluded = true },
			new OrSeparatorSearchCondition(),
			new WordSearchCondition { Word = "mountain" },
			new FolderSearchCondition { FolderPath = "/media", IncludeSubDirectories = true },
		];

		var restored = this._serializer.Deserialize(this._serializer.Serialize(conditions));

		restored.Select(x => x.DisplayText).ShouldBe(conditions.Select(x => x.DisplayText));
		restored[1].ShouldBeOfType<OrSeparatorSearchCondition>();
	}

	/// <summary>
	/// 壊れた内容や、いまの版が知らない種類を含む検索条件は、例外にならず空として読み込まれることを検証します。
	/// </summary>
	/// <param name="json">読み込む内容</param>
	[Theory]
	[InlineData("")]
	[InlineData("[{\"___Type\":\"word\"")]
	[InlineData("[{\"___Type\":\"unknown-future-condition\"}]")]
	[InlineData("null")]
	public void Deserialize_BrokenJson_ReturnsEmpty(string json) {
		this._serializer.Deserialize(json).ShouldBeEmpty();
	}

	private static TheoryData<Type> CollectTypes<T>() {
		return [.. typeof(WordSearchCondition).Assembly.GetTypes().Where(x => x is { IsClass: true, IsAbstract: false } && x.IsAssignableTo(typeof(T))).OrderBy(x => x.Name)];
	}

	/// <summary>
	/// 変更できるすべてのプロパティへ、既定値と異なる値を入れたインスタンスを作ります。
	/// </summary>
	/// <param name="type">作る種類</param>
	/// <returns>作成したインスタンス</returns>
	private object CreateFilled(Type type) {
		var instance = this._serviceProvider.GetRequiredService(type);
		foreach (var property in GetSettableProperties(type)) {
			property.SetValue(instance, CreateValue(property.PropertyType, property.Name));
		}
		return instance;
	}

	private static IEnumerable<PropertyInfo> GetSettableProperties(Type type) {
		// MediaTypeFilterItemObject.IsVideo は以前の版と互換を保つための値で、MediaType と独立には設定できない
		return type.GetProperties().Where(x => x.SetMethod is { IsPublic: true } && !(type == typeof(MediaTypeFilterItemObject) && x.Name == nameof(MediaTypeFilterItemObject.IsVideo)));
	}

	private static object CreateValue(Type propertyType, string name) {
		var type = Nullable.GetUnderlyingType(propertyType) ?? propertyType;
		if (type == typeof(string)) {
			return $"{name}の値";
		}
		if (type == typeof(bool)) {
			return true;
		}
		if (type == typeof(int)) {
			return 3;
		}
		if (type == typeof(long)) {
			return 5_000_000_000L;
		}
		if (type == typeof(double)) {
			return 12.5;
		}
		if (type == typeof(DateOnly)) {
			return new DateOnly(2026, 2, 28);
		}
		if (type == typeof(ComparableSize)) {
			return new ComparableSize(640, 480);
		}
		if (type == typeof(Address)) {
			return new Address { Type = "city", Name = "Kyoto", Parent = new Address { Type = "country", Name = "Japan" } };
		}
		if (type.IsEnum) {
			return Enum.GetValuesAsUnderlyingType(type).Cast<object>().Select(x => Enum.ToObject(type, x)).Last();
		}
		throw new NotSupportedException($"{name}（{type}）に入れる値を CreateValue に追加してください。");
	}

	private static void ShouldBeSameAddress(Address? restored, Address original) {
		restored.ShouldNotBeNull();
		(restored.Type, restored.Name, restored.IsYet, restored.IsFailure).ShouldBe((original.Type, original.Name, original.IsYet, original.IsFailure));
		if (original.Parent is { } parent) {
			ShouldBeSameAddress(restored.Parent, parent);
		} else {
			restored.Parent.ShouldBeNull();
		}
	}

	private static void ShouldHaveSameValues(object restored, object original) {
		restored.ShouldBeOfType(original.GetType());
		foreach (var property in GetSettableProperties(original.GetType())) {
			var expected = property.GetValue(original);
			var actual = property.GetValue(restored);
			if (expected is Address address) {
				ShouldBeSameAddress(actual as Address, address);
			} else {
				actual.ShouldBe(expected, property.Name);
			}
		}
	}
}