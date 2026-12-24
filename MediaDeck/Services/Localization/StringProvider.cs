using System.Collections.Concurrent;
using System.Globalization;
using System.Threading;

using MediaDeck.Composition.Interfaces;
using MediaDeck.Composition.Localization;

using Microsoft.Windows.ApplicationModel.Resources;

namespace MediaDeck.Services.Localization;

/// <summary>
/// <see cref="ResourceManager"/> を使用する <see cref="IStringProvider"/> 実装。
/// Unpackaged環境でも言語設定（PrimaryLanguageOverride）が確実に反映されるように ResourceContext を明示的に使用する。
/// </summary>
/// <remarks>
/// このクラスは <c>ConfigStore</c> の生成時（<c>SearchDefinitionsConfigModel</c> の初期化など）に、
/// <c>App</c> のコンストラクターで言語設定を適用するより前に文字列取得が呼ばれることがある。
/// そのため <c>PrimaryLanguageOverride</c> の変化を検知してリソースキャッシュを作り直し、
/// さらに <see cref="ResetResources"/> で明示的にキャッシュを破棄できるようにしている。
/// </remarks>
[Inject(InjectServiceLifetime.Singleton, typeof(IStringProvider))]
public class StringProvider : IStringProvider {
	private readonly Lock _lock = new();
	private readonly ConcurrentDictionary<string, IStringProvider> _languageProviders = new(StringComparer.OrdinalIgnoreCase);
	private volatile ResourceState? _resources;

	/// <summary>
	/// リソース検索に使うマップ・コンテキスト・解決済み言語タグ・生成時点の上書き言語をまとめた不変状態。
	/// </summary>
	/// <param name="Map">リソースマップ。</param>
	/// <param name="Context">リソースコンテキスト。</param>
	/// <param name="LanguageTag">実際に解決された言語タグ。</param>
	/// <param name="LanguageOverride">生成時点の <c>PrimaryLanguageOverride</c>。</param>
	private sealed record ResourceState(ResourceMap Map, ResourceContext Context, string LanguageTag, string LanguageOverride) {
		/// <summary>
		/// 一度引いた文字列（キーはリソースキー）。グループ名のようにファイルごとに引く文字列で、毎回リソースを検索しないようにする。
		/// 言語が変わるとこの状態ごと作り直されるため、古い言語の文字列は残らない。
		/// </summary>
		public ConcurrentDictionary<string, string> Strings { get; } = new(StringComparer.Ordinal);
	}

	/// <summary>
	/// 実際に読み込まれたリソースの言語タグ（<c>ja</c>、<c>zh-Hans</c> など）を取得します。
	/// </summary>
	public string LanguageTag {
		get {
			return this.GetResourceState().LanguageTag;
		}
	}

	/// <summary>
	/// キャッシュ済みのリソースコンテキストと言語タグを破棄し、次回取得時に現在の言語設定で再構築させます。
	/// </summary>
	public void ResetResources() {
		lock (this._lock) {
			this._resources = null;
		}
	}

	/// <summary>
	/// 現在の <c>PrimaryLanguageOverride</c> を安全に取得します。
	/// </summary>
	/// <returns>言語タグ。未設定または取得できない場合は空文字列。</returns>
	private static string GetPrimaryLanguageOverride() {
		try {
			return Microsoft.Windows.Globalization.ApplicationLanguages.PrimaryLanguageOverride ?? string.Empty;
		} catch {
			return string.Empty;
		}
	}

	/// <summary>
	/// 現在の言語設定に一致する <see cref="ResourceState"/> を取得します。
	/// </summary>
	/// <returns>現在の言語設定を反映した <see cref="ResourceState"/>。</returns>
	private ResourceState GetResourceState() {
		var currentOverride = GetPrimaryLanguageOverride();
		var cached = this._resources;
		if (cached != null && string.Equals(cached.LanguageOverride, currentOverride, StringComparison.Ordinal)) {
			return cached;
		}

		lock (this._lock) {
			currentOverride = GetPrimaryLanguageOverride();
			cached = this._resources;
			if (cached != null && string.Equals(cached.LanguageOverride, currentOverride, StringComparison.Ordinal)) {
				return cached;
			}

			var created = CreateResources(currentOverride);
			this._resources = created;
			return created;
		}
	}

	/// <summary>
	/// 文字列リソースの検索に使う <see cref="ResourceMap"/>、<see cref="ResourceContext"/>、および解決済みの言語タグを作成します。
	/// </summary>
	/// <param name="languageOverride">適用する <c>PrimaryLanguageOverride</c>。</param>
	/// <returns>作成した <see cref="ResourceState"/>。</returns>
	private static ResourceState CreateResources(string languageOverride) {
		var manager = new ResourceManager();
		var map = manager.MainResourceMap.GetSubtree("Resources");
		var context = manager.CreateResourceContext();

		// Unpackaged環境では、ResourceManager作成直後にPrimaryLanguageOverrideが反映されない場合があるため
		// 明示的にコンテキストの言語を上書きする
		if (!string.IsNullOrEmpty(languageOverride)) {
			context.QualifierValues["Language"] = languageOverride;
		}

		// 実際にロードされた .resw の言語タグを優先する（Packaged 版の未対応 OS 言語フォールバック等でも複数形規則を一致させるため）
		var resolvedLanguage = map.TryGetValue("WebViewerWeb_LanguageTag", context)?.ValueAsString;
		if (string.IsNullOrEmpty(resolvedLanguage)) {
			if (!string.IsNullOrEmpty(languageOverride)) {
				resolvedLanguage = languageOverride;
			} else if (context.QualifierValues.TryGetValue("Language", out var contextLanguage) && !string.IsNullOrEmpty(contextLanguage)) {
				resolvedLanguage = contextLanguage;
			} else {
				resolvedLanguage = CultureInfo.CurrentUICulture.Name;
			}
		}

		return new ResourceState(map, context, resolvedLanguage, languageOverride);
	}

	/// <summary>
	/// 指定したリソース状態からリソースキーに対応する文字列を取得します。見つからない場合や例外発生時は <c>null</c> を返します。
	/// </summary>
	/// <remarks>
	/// 見つかった文字列だけを覚える。見つからなかったことは覚えず、次に呼ばれたときに引き直す。
	/// </remarks>
	/// <param name="state">検索に使用するリソース状態。</param>
	/// <param name="key">リソースキー。</param>
	/// <returns>見つかった文字列。存在しない場合は <c>null</c>。</returns>
	private static string? TryGetString(ResourceState state, string key) {
		if (state.Strings.TryGetValue(key, out var cached)) {
			return cached;
		}
		try {
			// Windows App SDK の ResourceManager では、.resw の "A.B" は "A/B" として PRI に格納されるため、
			// ドットが含まれている場合はスラッシュに正規化して検索する
			var lookupKey = key.Contains('.') ? key.Replace('.', '/') : key;
			var candidate = state.Map.TryGetValue(lookupKey, state.Context)
				?? (lookupKey != key ? state.Map.TryGetValue(key, state.Context) : null);

			var value = candidate?.ValueAsString;
			if (value != null) {
				state.Strings[key] = value;
			}
			return value;
		} catch {
			return null;
		}
	}

	/// <inheritdoc />
	public string GetString(string key) {
		if (string.IsNullOrEmpty(key)) {
			return string.Empty;
		}

		var state = this.GetResourceState();
		return TryGetString(state, key) ?? key;
	}

	/// <inheritdoc />
	public string GetString(string key, params object?[] args) {
		var format = this.GetString(key);
		if (args == null || args.Length == 0) {
			return format;
		}
		try {
			return string.Format(CultureInfo.CurrentCulture, format, args);
		} catch (FormatException) {
			return format;
		}
	}

	/// <inheritdoc />
	public string GetPluralString(string baseKey, long count, params object?[] args) {
		if (string.IsNullOrEmpty(baseKey)) {
			return string.Empty;
		}

		var state = this.GetResourceState();
		return PluralRules.FormatPlural(baseKey, state.LanguageTag, count, key => TryGetString(state, key), args);
	}

	/// <inheritdoc />
	public IStringProvider ForLanguage(string languageTag) {
		if (string.IsNullOrWhiteSpace(languageTag)) {
			return this;
		}
		return this._languageProviders.GetOrAdd(languageTag, static tag => new FixedLanguageStringProvider(CreateResources(tag)));
	}

	/// <summary>
	/// 指定した言語のリソースから文字列を返す <see cref="IStringProvider"/>（<see cref="ForLanguage"/> で作る）。
	/// </summary>
	/// <param name="state">指定した言語で作ったリソース状態。</param>
	private sealed class FixedLanguageStringProvider(ResourceState state) : IStringProvider {
		/// <inheritdoc />
		public string GetString(string key) {
			return string.IsNullOrEmpty(key) ? string.Empty : TryGetString(state, key) ?? key;
		}

		/// <inheritdoc />
		public string GetString(string key, params object?[] args) {
			var format = this.GetString(key);
			if (args == null || args.Length == 0) {
				return format;
			}
			try {
				return string.Format(GetFormatCulture(state.LanguageTag), format, args);
			} catch (FormatException) {
				return format;
			}
		}

		/// <inheritdoc />
		public string GetPluralString(string baseKey, long count, params object?[] args) {
			if (string.IsNullOrEmpty(baseKey)) {
				return string.Empty;
			}
			return PluralRules.FormatPlural(baseKey, state.LanguageTag, count, key => TryGetString(state, key), args);
		}

		/// <inheritdoc />
		public IStringProvider ForLanguage(string languageTag) {
			return this;
		}

		/// <summary>
		/// 書式に使うカルチャを取得します。言語タグからカルチャを作れない場合はインバリアントカルチャを使います。
		/// </summary>
		/// <param name="languageTag">言語タグ。</param>
		/// <returns>書式に使うカルチャ。</returns>
		private static CultureInfo GetFormatCulture(string languageTag) {
			try {
				return CultureInfo.GetCultureInfo(languageTag);
			} catch (CultureNotFoundException) {
				return CultureInfo.InvariantCulture;
			}
		}
	}
}