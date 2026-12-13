using System.Threading;

using MediaDeck.Composition.Interfaces;

using Microsoft.Windows.ApplicationModel.Resources;

namespace MediaDeck.Services.Localization;

/// <summary>
/// <see cref="ResourceManager"/> を使用する <see cref="IStringProvider"/> 実装。
/// Unpackaged環境でも言語設定（PrimaryLanguageOverride）が確実に反映されるように ResourceContext を明示的に使用する。
/// </summary>
/// <remarks>
/// このクラスは <c>ConfigStore</c> の生成時など、<c>App</c> のコンストラクターで言語設定を適用するより前に
/// インスタンス化されることがある。そのため ResourceContext はコンストラクターでは作らず、
/// 最初に文字列を取得する時点で作成し、その時点の言語設定を反映させる。
/// </remarks>
[Inject(InjectServiceLifetime.Singleton, typeof(IStringProvider))]
public class StringProvider : IStringProvider {
	private readonly Lazy<(ResourceMap Map, ResourceContext Context)> _resources = new(CreateResources, LazyThreadSafetyMode.ExecutionAndPublication);

	/// <summary>
	/// 文字列リソースの検索に使う <see cref="ResourceMap"/> と <see cref="ResourceContext"/> を作成します。
	/// </summary>
	/// <returns>リソースマップとリソースコンテキストの組。</returns>
	private static (ResourceMap Map, ResourceContext Context) CreateResources() {
		var manager = new ResourceManager();
		var map = manager.MainResourceMap.GetSubtree("Resources");
		var context = manager.CreateResourceContext();

		// Unpackaged環境では、ResourceManager作成直後にPrimaryLanguageOverrideが反映されない場合があるため
		// 明示的にコンテキストの言語を上書きする
		var language = Microsoft.Windows.Globalization.ApplicationLanguages.PrimaryLanguageOverride;
		if (!string.IsNullOrEmpty(language)) {
			context.QualifierValues["Language"] = language;
		}
		return (map, context);
	}

	/// <inheritdoc />
	public string GetString(string key) {
		if (string.IsNullOrEmpty(key)) {
			return string.Empty;
		}

		try {
			// Windows App SDK の ResourceManager では、.resw の "A.B" は "A/B" として PRI に格納されるため、
			// ドットが含まれている場合はスラッシュに正規化して検索する
			var lookupKey = key.Contains('.') ? key.Replace('.', '/') : key;
			var (map, context) = this._resources.Value;
			var candidate = map.TryGetValue(lookupKey, context)
				?? (lookupKey != key ? map.TryGetValue(key, context) : null);

			return candidate?.ValueAsString ?? key;
		} catch {
			return key;
		}
	}

	/// <inheritdoc />
	public string GetString(string key, params object?[] args) {
		var format = this.GetString(key);
		if (args == null || args.Length == 0) {
			return format;
		}
		try {
			return string.Format(System.Globalization.CultureInfo.CurrentCulture, format, args);
		} catch (FormatException) {
			return format;
		}
	}
}