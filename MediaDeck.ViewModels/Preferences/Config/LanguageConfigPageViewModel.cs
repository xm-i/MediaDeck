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
		new LanguageOption { Tag = "pt-BR", DisplayName = "Português (Brasil) (pt-BR)" },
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
	/// 選択中の言語オプション
	/// </summary>
	public BindableReactiveProperty<LanguageOption> SelectedLanguage {
		get;
	}

	public LanguageConfigPageViewModel(LanguageConfigModel languageConfig, IStringProvider stringProvider) {
		this.PageName = stringProvider.GetString("Config_Language_Name");
		this.PageDescription = stringProvider.GetString("Config_Language_Description");

		this.LanguageOptions = [
			new LanguageOption { Tag = string.Empty, DisplayName = stringProvider.GetString("Config_Language_SystemDefault") },
			..SupportedLanguages,
		];

		var currentTag = languageConfig.Language.Value;
		var initial = Array.Find(this.LanguageOptions, x => x.Tag == currentTag)
					  ?? this.LanguageOptions[0];

		this.SelectedLanguage = new BindableReactiveProperty<LanguageOption>(initial).AddTo(this.CompositeDisposable);

		// ViewModel の選択変更を Model に反映
		this.SelectedLanguage
			.Subscribe(opt => languageConfig.Language.Value = opt?.Tag ?? string.Empty)
			.AddTo(this.CompositeDisposable);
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