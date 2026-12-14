using System.Text.Json;
using System.Text.Json.Serialization.Metadata;

using AutoDiAttributes;
using MediaDeck.Composition.Interfaces.Files;
using MediaDeck.Store.SerializerContext;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace MediaDeck.Store.State;

/// <summary>
/// 検索条件の一覧を、タブ状態の保存と同じ形式の JSON に変換するサービス。
/// </summary>
[Inject(InjectServiceLifetime.Singleton, typeof(ISearchConditionSerializer))]
public class SearchConditionSerializer : ISearchConditionSerializer {
	private readonly IServiceScopeFactory _scopeFactory;
	private readonly ILogger<SearchConditionSerializer> _logger;

	private readonly JsonSerializerOptions _options = new() {
		TypeInfoResolver = StateJsonSerializerContext.Default.WithAddedModifier(global::GenJsonConfig.ForJsonConverterRegistry.ApplyPolymorphism)
	};

	/// <summary>
	/// <see cref="SearchConditionSerializer"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="scopeFactory">検索条件の復元に使うサービススコープのファクトリ</param>
	/// <param name="logger">ロガー</param>
	public SearchConditionSerializer(IServiceScopeFactory scopeFactory, ILogger<SearchConditionSerializer> logger) {
		this._scopeFactory = scopeFactory;
		this._logger = logger;
	}

	/// <inheritdoc />
	public string Serialize(IEnumerable<ISearchCondition> conditions) {
		ArgumentNullException.ThrowIfNull(conditions);
		var dtos = conditions.Select(x => ISearchConditionForJson.CreateJson(x)).ToList();
		return JsonSerializer.Serialize(dtos, this._options);
	}

	/// <inheritdoc />
	public IReadOnlyList<ISearchCondition> Deserialize(string json) {
		ArgumentNullException.ThrowIfNull(json);
		try {
			var dtos = JsonSerializer.Deserialize<List<ISearchConditionForJson>>(json, this._options);
			if (dtos == null) {
				return [];
			}
			using var scope = this._scopeFactory.CreateScope();
			return dtos.Select(x => ISearchConditionForJson.CreateModel(x, scope.ServiceProvider)).ToList();
		} catch (Exception ex) when (ex is JsonException or NotSupportedException or InvalidOperationException) {
			this._logger.LogWarning(ex, "検索条件の JSON を読み込めませんでした。");
			return [];
		}
	}
}