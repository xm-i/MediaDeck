using System.Text.Json.Serialization;
using MediaDeck.Composition.Interfaces.Files;
using MediaDeck.Composition.Interfaces.Notifications;
using MediaDeck.Composition.Stores.State.Model;
using MediaDeck.Core.Models.Files.Filter.FilterItemObjects;
using MediaDeck.Core.Models.Files.SearchConditions;
using MediaDeck.Store.Converters;

namespace MediaDeck.Store.SerializerContext;

[JsonSourceGenerationOptions(
	WriteIndented = true,
	Converters = [typeof(GuidJsonConverter)]
)]
[JsonSerializable(typeof(RootStateModelForJson))]
[JsonSerializable(typeof(AppStateModelForJson))]
[JsonSerializable(typeof(TabStateModelForJson))]
[JsonSerializable(typeof(WindowStateModelForJson))]
[JsonSerializable(typeof(ISearchConditionForJson))]
[JsonSerializable(typeof(List<ISearchConditionForJson>))]
[JsonSerializable(typeof(AddressSearchConditionForJson))]
[JsonSerializable(typeof(FolderSearchConditionForJson))]
[JsonSerializable(typeof(TagSearchConditionForJson))]
[JsonSerializable(typeof(WordSearchConditionForJson))]
[JsonSerializable(typeof(IFilterItemObjectForJson))]
[JsonSerializable(typeof(ExistsFilterItemObjectForJson))]
[JsonSerializable(typeof(FilePathFilterItemObjectForJson))]
[JsonSerializable(typeof(LocationFilterItemObjectForJson))]
[JsonSerializable(typeof(MediaTypeFilterItemObjectForJson))]
[JsonSerializable(typeof(RateFilterItemObjectForJson))]
[JsonSerializable(typeof(TagFilterItemObjectForJson))]
[JsonSerializable(typeof(ResolutionFilterItemObjectForJson))]
[JsonSerializable(typeof(DurationFilterItemObjectForJson))]
[JsonSerializable(typeof(FolderGroupFilterItemObjectForJson))]
[JsonSerializable(typeof(FavoriteFilterItemObjectForJson))]
[JsonSerializable(typeof(DateTimeFilterItemObjectForJson))]
[JsonSerializable(typeof(FileSizeFilterItemObjectForJson))]
[JsonSerializable(typeof(ExtensionFilterItemObjectForJson))]
[JsonSerializable(typeof(UsageCountFilterItemObjectForJson))]
[JsonSerializable(typeof(CameraFilterItemObjectForJson))]
[JsonSerializable(typeof(DescriptionFilterItemObjectForJson))]
[JsonSerializable(typeof(CustomPropertyFilterItemObjectForJson))]
[JsonSerializable(typeof(TagPresenceFilterItemObjectForJson))]
[JsonSerializable(typeof(OrientationFilterItemObjectForJson))]
[JsonSerializable(typeof(HealthStatusFilterItemObjectForJson))]
[JsonSerializable(typeof(CloudOnlyFilterItemObjectForJson))]
[JsonSerializable(typeof(PropertySearchConditionForJson))]
[JsonSerializable(typeof(CustomPropertySearchConditionForJson))]
[JsonSerializable(typeof(MetadataSearchConditionForJson))]
[JsonSerializable(typeof(AlbumSearchConditionForJson))]
[JsonSerializable(typeof(OrSeparatorSearchConditionForJson))]
[JsonSerializable(typeof(GeoBoundsSearchConditionForJson))]
[JsonSerializable(typeof(CalendarPeriodSearchConditionForJson))]
[JsonSerializable(typeof(ListViewerColumnStateModelForJson))]
[JsonSerializable(typeof(DefaultTabStateModelForJson))]
[JsonSerializable(typeof(VideoPlayerAudioStateModelForJson))]
[JsonSerializable(typeof(WindowPlacementStateModelForJson))]
public partial class StateJsonSerializerContext : JsonSerializerContext {
	static StateJsonSerializerContext() {
	}
}