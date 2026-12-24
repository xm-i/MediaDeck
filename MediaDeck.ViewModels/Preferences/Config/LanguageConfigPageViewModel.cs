using System.Globalization;

using MediaDeck.Common.Base;
using MediaDeck.Composition.Interfaces;
using MediaDeck.Composition.Stores.Config.Model;

namespace MediaDeck.ViewModels.Preferences.Config;

[Inject(InjectServiceLifetime.Transient)]
public class LanguageConfigPageViewModel : ViewModelBase, IConfigPageViewModel {
	/// <summary>
	/// ページ名
	/// </summary>
	public string PageName {
		get;
	}

	/// <summary>
	/// ページのアイコン（Segoe Fluent Icons のグリフ文字）
	/// </summary>
	public string PageIconGlyph {
		get;
	} = "\uF2B7";

	/// <summary>
	/// ページの説明
	/// </summary>
	public string PageDescription {
		get;
	}

	/// <summary>
	/// アプリが対応している表示言語の一覧。
	/// </summary>
	/// <remarks>
	/// 表示名はどの言語で表示中でも読めるよう、各言語自身の表記で記述する。
	/// 言語を追加する場合は、<c>Strings/&lt;言語&gt;/Resources.resw</c>（MediaDeck と MediaDeck.MediaItemTypes.UI の両方）と
	/// パッケージマニフェストの <c>Resources</c> もあわせて追加すること（RepositoryConsistencyTests で検証される）。
	/// </remarks>
	public static IReadOnlyList<LanguageOption> SupportedLanguages {
		get;
	} = [
		new LanguageOption { Tag = "ja-JP", DisplayName = "日本語 (ja-JP)" },
		new LanguageOption { Tag = "en-US", DisplayName = "English (en-US)" },
		new LanguageOption { Tag = "zh-CN", DisplayName = "简体中文 (zh-CN)" },
		new LanguageOption { Tag = "zh-TW", DisplayName = "繁體中文 (zh-TW)" },
		new LanguageOption { Tag = "ko-KR", DisplayName = "한국어 (ko-KR)" },
		new LanguageOption { Tag = "de-DE", DisplayName = "Deutsch (de-DE)" },
		new LanguageOption { Tag = "es-ES", DisplayName = "Español (es-ES)" },
		new LanguageOption { Tag = "fr-FR", DisplayName = "Français (fr-FR)" },
		new LanguageOption { Tag = "pt-BR", DisplayName = "Português do Brasil (pt-BR)" },
		new LanguageOption { Tag = "ru-RU", DisplayName = "Русский (ru-RU)" },
		new LanguageOption { Tag = "it-IT", DisplayName = "Italiano (it-IT)" },
	];

	/// <summary>
	/// 言語選択肢 (Tag = BCP-47 タグ、空文字でシステム既定)
	/// </summary>
	public LanguageOption[] LanguageOptions {
		get;
	}

	/// <summary>
	/// 画面初期化時点の言語設定タグ
	/// </summary>
	private readonly string _initialTag;

	/// <summary>
	/// 選択中の言語オプション
	/// </summary>
	public BindableReactiveProperty<LanguageOption> SelectedLanguage {
		get;
	}

	/// <summary>
	/// 初期状態から言語が変更され、再起動が必要かどうか
	/// </summary>
	public BindableReactiveProperty<bool> IsRestartRequired {
		get;
	}

	public LanguageConfigPageViewModel(LanguageConfigModel languageConfig, IStringProvider stringProvider) {
		this.PageName = stringProvider.GetString("Config_Language_Name");
		this.PageDescription = stringProvider.GetString("Config_Language_Description");

		this.LanguageOptions = [
			new LanguageOption { Tag = string.Empty, DisplayName = stringProvider.GetString("Config_Language_SystemDefault") },
			..SupportedLanguages,
		];

		this._initialTag = languageConfig.Language.Value;
		var initial = Array.Find(this.LanguageOptions, x => x.Tag == this._initialTag)
					  ?? this.LanguageOptions[0];

		this.SelectedLanguage = new BindableReactiveProperty<LanguageOption>(initial).AddTo(this.CompositeDisposable);
		this.IsRestartRequired = new BindableReactiveProperty<bool>(false).AddTo(this.CompositeDisposable);

		// ViewModel の選択変更を Model に反映し、初期値から変わっていれば再起動案内を表示する
		this.SelectedLanguage
			.Subscribe(opt => {
				var tag = opt?.Tag ?? string.Empty;
				languageConfig.Language.Value = tag;
				this.IsRestartRequired.Value = !string.Equals(tag, this._initialTag, StringComparison.Ordinal);
			})
			.AddTo(this.CompositeDisposable);
	}

	/// <summary>
	/// 「システム既定」が選ばれているときに使う表示言語を、OS の表示言語から決めます。
	/// </summary>
	/// <remarks>
	/// 対応言語に同じタグがあればそれを、なければ同じ言語（中国語は簡体字・繁体字の別）を選び、
	/// どれにも当てはまらない場合は英語を返す。Unpackaged 環境では言語の上書きを空にできないため、ここで解決した値を設定する。
	/// </remarks>
	/// <param name="uiCulture">OS の表示言語</param>
	/// <returns>対応言語の BCP-47 タグ</returns>
	public static string ResolveSystemDefaultLanguage(CultureInfo uiCulture) {
		const string fallback = "en-US";
		var exact = SupportedLanguages.FirstOrDefault(x => string.Equals(x.Tag, uiCulture.Name, StringComparison.OrdinalIgnoreCase));
		if (exact != null) {
			return exact.Tag;
		}

		var language = uiCulture.TwoLetterISOLanguageName;
		if (string.Equals(language, "zh", StringComparison.OrdinalIgnoreCase)) {
			// zh-Hant・zh-TW・zh-HK・zh-MO は繁体字、それ以外の中国語は簡体字とみなす
			var name = uiCulture.Name;
			var isTraditional = name.Contains("Hant", StringComparison.OrdinalIgnoreCase)
				|| name.EndsWith("-TW", StringComparison.OrdinalIgnoreCase)
				|| name.EndsWith("-HK", StringComparison.OrdinalIgnoreCase)
				|| name.EndsWith("-MO", StringComparison.OrdinalIgnoreCase);
			return isTraditional ? "zh-TW" : "zh-CN";
		}

		var sameLanguage = SupportedLanguages.FirstOrDefault(x => x.Tag.StartsWith(language + "-", StringComparison.OrdinalIgnoreCase));
		return sameLanguage?.Tag ?? fallback;
	}
}

/// <summary>
/// 言語の選択肢
/// </summary>
public sealed class LanguageOption {
	public string Tag {
		get;
		init;
	} = string.Empty;

	public string DisplayName {
		get;
		init;
	} = string.Empty;

	public override string ToString() {
		return this.DisplayName;
	}
}