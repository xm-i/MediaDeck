using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces.Tags;
using MediaDeck.Core.Models.Files.SearchConditions;
using MediaDeck.Core.Models.Maps;
using Moq;
using Shouldly;

namespace MediaDeck.Core.Tests.Models.Files.SearchConditions;

public class SearchConditionDisplayHelperTests {
	private readonly StubStringProvider _strings = new();

	/// <summary>
	/// 地図の範囲の境界は方位の文字をリソースで切り替え、座標の小数点は地域設定にかかわらず「.」にすることを検証します。
	/// </summary>
	[Fact]
	public void GeoBounds_FormatsRangeWithResourceAndInvariantNumbers() {
		using var _ = new TestCultureScope("de-DE");
		var strings = new Mock<MediaDeck.Composition.Interfaces.IStringProvider>();
		strings.Setup(x => x.GetString(It.IsAny<string>())).Returns<string>(key => key);
		strings.Setup(x => x.GetString(It.IsAny<string>(), It.IsAny<object?[]>()))
			.Returns<string, object?[]>((key, args) => $"{key}[{string.Join("|", args)}]");
		var condition = new GeoBoundsSearchCondition { North = 35.75, South = 35.5, West = 139.25, East = 139.875 };

		var display = SearchConditionDisplayHelper.Format(condition, strings.Object);

		display.Value.ShouldBe("35.625, 139.563");
		display.ToolTip.ShouldContain("SearchToken_GeoBoundsRangeFormat[35.75|35.5|139.25|139.875]");
	}

	[Fact]
	public void Word_ShowsWordOnly() {
		var display = SearchConditionDisplayHelper.Format(new WordSearchCondition { Word = "sunset" }, this._strings);
		display.Kind.ShouldBe(SearchConditionKind.Word);
		display.KindName.ShouldBe("SearchToken_Kind_Word");
		display.Value.ShouldBe("sunset");
	}

	[Fact]
	public void Folder_ShowsLastSegment_AndFullPathInToolTip() {
		var display = SearchConditionDisplayHelper.Format(new FolderSearchCondition { FolderPath = @"C:\Users\admin\Pictures\Trip", IncludeSubDirectories = true }, this._strings);
		display.Kind.ShouldBe(SearchConditionKind.Folder);
		display.Value.ShouldBe("Trip");
		display.Detail.ShouldBe(@"C:\Users\admin\Pictures");
		display.IncludesChildren.ShouldBeTrue();
		display.ToolTip.ShouldContain("SearchToken_IncludeSubFolders");
	}

	[Theory]
	[InlineData(@"C:\", @"C:\")]
	[InlineData(@"C:\Photos\", "Photos")]
	[InlineData("旅行/2024", "2024")]
	[InlineData("旅行", "旅行")]
	public void GetLastSegment_HandlesRootsAndSeparators(string path, string expected) {
		SearchConditionDisplayHelper.GetLastSegment(path).ShouldBe(expected);
	}

	[Theory]
	[InlineData(@"C:\Photos", @"C:\")]
	[InlineData(@"C:\Photos\Trip", @"C:\Photos")]
	[InlineData("旅行/2024", "旅行")]
	[InlineData("旅行", null)]
	public void GetParent_HandlesRootsAndSeparators(string path, string? expected) {
		SearchConditionDisplayHelper.GetParent(path).ShouldBe(expected);
	}

	[Fact]
	public void Album_ShowsLastSegment() {
		var display = SearchConditionDisplayHelper.Format(new AlbumSearchCondition { AlbumPath = "旅行/2024", IncludeSubAlbums = false }, this._strings);
		display.Kind.ShouldBe(SearchConditionKind.Album);
		display.Value.ShouldBe("2024");
		display.IncludesChildren.ShouldBeFalse();
	}

	[Fact]
	public void Address_ShowsName() {
		var display = SearchConditionDisplayHelper.Format(new AddressSearchCondition { Address = new Address([]) { Name = "Tokyo" } }, this._strings);
		display.Kind.ShouldBe(SearchConditionKind.Address);
		display.Value.ShouldBe("Tokyo");
	}

	/// <summary>
	/// 階層付き住所の表示で親階層が補足に入り、同名異階層・特殊ノードの識別子が区別されることを検証します。
	/// </summary>
	[Fact]
	public void Address_WithHierarchy_SetsParentDetailAndDistinctIdentities() {
		var strings = new Mock<MediaDeck.Composition.Interfaces.IStringProvider>();
		strings.Setup(x => x.GetString(It.IsAny<string>())).Returns<string>(key => key);
		strings.Setup(x => x.GetString(It.IsAny<string>(), It.IsAny<object?[]>()))
			.Returns<string, object?[]>((key, args) => $"{key}[{string.Join("|", args)}]");

		var tokyo = new Address { Type = "region", Name = "Tokyo" };
		var hiroshima = new Address { Type = "region", Name = "Hiroshima" };
		var tokyoFuchu = new AddressSearchCondition { Address = new Address { Parent = tokyo, Type = "city", Name = "Fuchu" } };
		var hiroshimaFuchu = new AddressSearchCondition { Address = new Address { Parent = hiroshima, Type = "city", Name = "Fuchu" } };
		var notAcquired = new AddressSearchCondition { Address = new Address { IsYet = true } };
		var unavailable = new AddressSearchCondition { Address = new Address { IsFailure = true } };

		var display = SearchConditionDisplayHelper.Format(tokyoFuchu, strings.Object);
		display.Value.ShouldBe("Fuchu");
		display.Detail.ShouldBe("Tokyo");
		display.ToolTip.ShouldContain("Tokyo / Fuchu");

		tokyoFuchu.GetIdentity().ShouldNotBe(hiroshimaFuchu.GetIdentity());
		notAcquired.GetIdentity().ShouldNotBe(unavailable.GetIdentity());
		tokyoFuchu.WithExcluded(true).GetIdentity().ShouldNotBe(tokyoFuchu.GetIdentity());
	}

	/// <summary>
	/// 住所が未取得・取得不可の座標をまとめた場所（名前なし）は、表示言語の文言を表示することを検証します。
	/// </summary>
	/// <param name="isYet">未取得の座標か</param>
	/// <param name="isFailure">取得できなかった座標か</param>
	/// <param name="expectedKey">表示するリソースキー</param>
	[Theory]
	[InlineData(true, false, "SearchToken_Address_NotAcquired")]
	[InlineData(false, true, "SearchToken_Address_Unavailable")]
	public void Address_WithoutName_ShowsLocalizedStatus(bool isYet, bool isFailure, string expectedKey) {
		var display = SearchConditionDisplayHelper.Format(new AddressSearchCondition { Address = new Address([]) { IsYet = isYet, IsFailure = isFailure } }, this._strings);
		display.Value.ShouldBe(expectedKey);
	}

	[Fact]
	public void Tag_DoesNotIncludeRepresentativeTextInValue() {
		var tag = new Mock<ITagModel>();
		tag.Setup(x => x.TagId).Returns(1);
		tag.Setup(x => x.TagName).Returns("風景");
		var tagsManager = new Mock<ITagsManager>();
		tagsManager.Setup(x => x.FindTagById(1)).Returns(tag.Object);
		var condition = new TagSearchCondition(tagsManager.Object) { TagId = 1, RepresentativeText = "fukei" };

		var display = SearchConditionDisplayHelper.Format(condition, this._strings);

		display.Kind.ShouldBe(SearchConditionKind.Tag);
		display.Value.ShouldBe("風景");
		display.Detail.ShouldBe("SearchToken_TagMatchedFormat");
	}

	[Fact]
	public void Tag_NotFound_ShowsId() {
		var tagsManager = new Mock<ITagsManager>();
		var display = SearchConditionDisplayHelper.Format(new TagSearchCondition(tagsManager.Object) { TagId = 9 }, this._strings);
		display.Value.ShouldBe("#9");
	}

	[Fact]
	public void Property_Configured_UsesPropertyNameAsKind_AndSymbolInValue() {
		var condition = new PropertySearchCondition { PropertyName = "Rate", Operator = SearchTypeComparison.GreaterThanOrEqual, Value = "3", IsConfigured = true };
		var display = SearchConditionDisplayHelper.Format(condition, this._strings);
		display.Kind.ShouldBe(SearchConditionKind.Property);
		// スタブの文字列プロバイダーはリソースが無い扱いなので、プロパティ名がそのまま種類名になる
		display.KindName.ShouldBe("Rate");
		display.Value.ShouldBe("≥ 3");
	}

	[Fact]
	public void Property_Unconfigured_ShowsPropertyName() {
		var display = SearchConditionDisplayHelper.Format(new PropertySearchCondition { PropertyName = "FileSize" }, this._strings);
		display.KindName.ShouldBe("SearchToken_Kind_Property");
		display.Value.ShouldBe("FileSize");
	}

	[Fact]
	public void Property_FileSize_IsHumanized() {
		var condition = new PropertySearchCondition { PropertyName = "FileSize", Operator = SearchTypeComparison.LessThan, Value = "1048576", IsConfigured = true };
		SearchConditionDisplayHelper.Format(condition, this._strings).Value.ShouldEndWith(" MB");
	}

	[Fact]
	public void Property_FileSize_WithUnit_IsHumanized() {
		var condition = new PropertySearchCondition { PropertyName = "FileSize", Operator = SearchTypeComparison.GreaterThanOrEqual, Value = "400MB", IsConfigured = true };
		var value = SearchConditionDisplayHelper.Format(condition, this._strings).Value;
		value.ShouldStartWith("≥ 400");
		value.ShouldEndWith(" MB");
	}

	[Fact]
	public void Property_Bool_IsLocalized() {
		var condition = new PropertySearchCondition { PropertyName = "IsExists", Operator = SearchTypeComparison.Equal, Value = "False", IsConfigured = true };
		SearchConditionDisplayHelper.Format(condition, this._strings).Value.ShouldBe("= SearchToken_False");
	}

	[Fact]
	public void Metadata_Unconfigured_ShowsStubLabel() {
		var display = SearchConditionDisplayHelper.Format(new MetadataSearchCondition(), this._strings);
		display.Kind.ShouldBe(SearchConditionKind.Metadata);
		display.KindName.ShouldBe("SearchToken_Kind_Metadata");
		display.Value.ShouldBe("SearchToken_MetadataStubValue");
	}

	[Fact]
	public void Metadata_ConfiguredWithKey_ShowsKeyAndValue() {
		var condition = new MetadataSearchCondition {
			Key = "Exif IFD0/Software",
			Operator = SearchTypeComparison.Contains,
			Value = "Photoshop",
			IsConfigured = true,
		};
		var display = SearchConditionDisplayHelper.Format(condition, this._strings);
		display.Kind.ShouldBe(SearchConditionKind.Metadata);
		display.KindName.ShouldBe("Exif IFD0/Software");
		display.Value.ShouldBe("SearchToken_ContainsFormat");
	}

	[Fact]
	public void Metadata_ConfiguredWithoutKey_ShowsAnyKeyAndEqual() {
		var condition = new MetadataSearchCondition {
			Key = string.Empty,
			Operator = SearchTypeComparison.Equal,
			Value = "Canon",
			IsConfigured = true,
		};
		var display = SearchConditionDisplayHelper.Format(condition, this._strings);
		display.Kind.ShouldBe(SearchConditionKind.Metadata);
		display.KindName.ShouldBe("SearchToken_MetadataAnyKey");
		display.Value.ShouldBe("= Canon");
	}

	[Fact]
	public void Metadata_NumericAndDate_UseOperatorSymbolsAndLocalizedDate() {
		var numeric = new MetadataSearchCondition {
			Key = "Exif SubIFD/ISO Speed Ratings",
			Operator = SearchTypeComparison.GreaterThanOrEqual,
			Value = "800",
			IsConfigured = true,
		};
		SearchConditionDisplayHelper.Format(numeric, this._strings).Value.ShouldBe("≥ 800");

		var dateCondition = new MetadataSearchCondition {
			Key = "Exif SubIFD/Date/Time Original",
			Operator = SearchTypeComparison.LessThanOrEqual,
			Value = "2024-05-01",
			IsConfigured = true,
		};
		var expectedDate = new DateTime(2024, 5, 1).ToString("d", System.Globalization.CultureInfo.CurrentCulture);
		SearchConditionDisplayHelper.Format(dateCondition, this._strings).Value.ShouldBe($"≤ {expectedDate}");
	}

	[Fact]
	public void Property_Duration_IsHumanized() {
		var conditionSeconds = new PropertySearchCondition { PropertyName = "Duration", Operator = SearchTypeComparison.GreaterThan, Value = "600", IsConfigured = true };
		var conditionUnit = new PropertySearchCondition { PropertyName = "Duration", Operator = SearchTypeComparison.GreaterThanOrEqual, Value = "10m", IsConfigured = true };

		SearchConditionDisplayHelper.Format(conditionSeconds, this._strings).Value.ShouldBe("> 10:00");
		SearchConditionDisplayHelper.Format(conditionUnit, this._strings).Value.ShouldBe("≥ 10:00");
	}

	[Fact]
	public void GetPropertyDisplayName_FallsBackToPropertyName() {
		SearchConditionDisplayHelper.GetPropertyDisplayName("Width", this._strings).ShouldBe("Width");
	}

	/// <summary>
	/// HealthStatus 列挙型プロパティの値がローカライズキー経由でフォーマットされることを検証します。
	/// </summary>
	[Fact]
	public void Property_HealthStatus_FormatsEnumValue() {
		var condition = new PropertySearchCondition {
			PropertyName = "HealthStatus",
			Operator = SearchTypeComparison.Equal,
			Value = nameof(FileHealthStatus.ReadError),
			IsConfigured = true,
		};

		SearchConditionDisplayHelper.Format(condition, this._strings).Value.ShouldBe("= ReadError");
		SearchConditionDisplayHelper.GetEnumValueDisplayName(typeof(FileHealthStatus), nameof(FileHealthStatus.ReadError), this._strings).ShouldBe("ReadError");
	}

	/// <summary>
	/// 時刻を含む日時検索条件は時刻まで（<c>G</c>）、日付のみの条件は日付だけ（<c>d</c>）で表示されることを検証します。
	/// </summary>
	[Fact]
	public void DateTime_WithTime_IncludesTimeInDisplay() {
		var dateOnly = new DateTime(2024, 5, 1);
		var withTime = new DateTime(2024, 5, 1, 12, 34, 56);
		var culture = System.Globalization.CultureInfo.CurrentCulture;

		var propertyDateOnly = new PropertySearchCondition {
			PropertyName = "CreationTime",
			Operator = SearchTypeComparison.Equal,
			Value = "2024-05-01",
			IsConfigured = true,
		};
		var propertyWithTime = new PropertySearchCondition {
			PropertyName = "CreationTime",
			Operator = SearchTypeComparison.GreaterThanOrEqual,
			Value = "2024-05-01 12:34:56",
			IsConfigured = true,
		};
		var metadataWithTime = new MetadataSearchCondition {
			Key = "Exif SubIFD/Date/Time Original",
			Operator = SearchTypeComparison.LessThan,
			Value = "2024-05-01 12:34:56",
			IsConfigured = true,
		};
		var metadataExifDateOnly = new MetadataSearchCondition {
			Key = "GPS/GPS Date Stamp",
			Operator = SearchTypeComparison.Equal,
			Value = "2024:05:01",
			IsConfigured = true,
		};

		SearchConditionDisplayHelper.Format(propertyDateOnly, this._strings).Value.ShouldBe($"= {dateOnly.ToString("d", culture)}");
		SearchConditionDisplayHelper.Format(propertyWithTime, this._strings).Value.ShouldBe($"≥ {withTime.ToString("G", culture)}");
		SearchConditionDisplayHelper.Format(metadataWithTime, this._strings).Value.ShouldBe($"< {withTime.ToString("G", culture)}");
		SearchConditionDisplayHelper.Format(metadataExifDateOnly, this._strings).Value.ShouldBe($"= {dateOnly.ToString("d", culture)}");
	}
}