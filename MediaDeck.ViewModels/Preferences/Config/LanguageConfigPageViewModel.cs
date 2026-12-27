using System.Globalization;

using MediaDeck.Common.Base;
using MediaDeck.Common.Utilities;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces;
using MediaDeck.Composition.Stores.Config.Model;

namespace MediaDeck.ViewModels.Preferences.Config;

/// <summary>
/// 表示言語と日付の表示を設定するページの ViewModel。
/// </summary>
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
	/// 日付の形式の見本に使う日付。月と日を取り違えないよう、12 より大きい日にする
	/// </summary>
	private static readonly DateOnly SampleDate = new(2026, 12, 31);

	/// <summary>
	/// 日付の形式の選択肢
	/// </summary>
	public DateFormatOption[] DateFormatOptions {
		get;
	}

	/// <summary>
	/// 週の始まりの曜日の選択肢
	/// </summary>
	public FirstDayOfWeekOption[] FirstDayOfWeekOptions {
		get;
	}

	/// <summary>
	/// 選択中の言語オプション
	/// </summary>
	public BindableReactiveProperty<LanguageOption> SelectedLanguage {
		get;
	}

	/// <summary>
	/// 選択中の日付の形式
	/// </summary>
	public BindableReactiveProperty<DateFormatOption> SelectedDateFormat {
		get;
	}

	/// <summary>
	/// 選択中の週の始まりの曜日
	/// </summary>
	public BindableReactiveProperty<FirstDayOfWeekOption> SelectedFirstDayOfWeek {
		get;
	}

	/// <summary>
	/// 初期状態からいずれかの設定が変更され、再起動が必要かどうか
	/// </summary>
	public BindableReactiveProperty<bool> IsRestartRequired {
		get;
	}

	/// <summary>
	/// <see cref="LanguageConfigPageViewModel"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="languageConfig">表示言語と日付の表示の設定</param>
	/// <param name="stringProvider">文字列プロバイダー</param>
	public LanguageConfigPageViewModel(LanguageConfigModel languageConfig, IStringProvider stringProvider) {
		this.PageName = stringProvider.GetString("Config_Language_Name");
		this.PageDescription = stringProvider.GetString("Config_Language_Description");

		this.LanguageOptions = [
			new LanguageOption { Tag = string.Empty, DisplayName = stringProvider.GetString("Config_Language_SystemDefault") },
			..SupportedLanguages,
		];
		this.DateFormatOptions = CreateDateFormatOptions(stringProvider);
		this.FirstDayOfWeekOptions = CreateFirstDayOfWeekOptions(stringProvider);

		var initialTag = languageConfig.Language.Value;

		this.SelectedLanguage = new BindableReactiveProperty<LanguageOption>(
			Array.Find(this.LanguageOptions, x => x.Tag == initialTag) ?? this.LanguageOptions[0]).AddTo(this.CompositeDisposable);
		this.SelectedDateFormat = new BindableReactiveProperty<DateFormatOption>(
			Array.Find(this.DateFormatOptions, x => x.DateFormat == languageConfig.DateFormat.Value) ?? this.DateFormatOptions[0]).AddTo(this.CompositeDisposable);
		this.SelectedFirstDayOfWeek = new BindableReactiveProperty<FirstDayOfWeekOption>(
			Array.Find(this.FirstDayOfWeekOptions, x => x.DayOfWeek == languageConfig.FirstDayOfWeek.Value) ?? this.FirstDayOfWeekOptions[0]).AddTo(this.CompositeDisposable);
		this.IsRestartRequired = new BindableReactiveProperty<bool>(false).AddTo(this.CompositeDisposable);

		// 設定ファイルに未知の値がある場合は「自動」で起動しているため、保存されている値ではなく選択肢の値と比べる
		var initialDateFormat = this.SelectedDateFormat.Value.DateFormat;
		var initialFirstDayOfWeek = this.SelectedFirstDayOfWeek.Value.DayOfWeek;

		// ViewModel の選択変更を Model に反映する（画面側の選択が外れて null が届いても、設定は変えない）
		this.SelectedLanguage
			.Where(opt => opt is not null)
			.Subscribe(opt => languageConfig.Language.Value = opt.Tag)
			.AddTo(this.CompositeDisposable);
		this.SelectedDateFormat
			.Where(opt => opt is not null)
			.Subscribe(opt => languageConfig.DateFormat.Value = opt.DateFormat)
			.AddTo(this.CompositeDisposable);
		this.SelectedFirstDayOfWeek
			.Where(opt => opt is not null)
			.Subscribe(opt => languageConfig.FirstDayOfWeek.Value = opt.DayOfWeek)
			.AddTo(this.CompositeDisposable);

		// どれかが初期値から変わっていれば再起動案内を表示する
		languageConfig.Language
			.CombineLatest(languageConfig.DateFormat, languageConfig.FirstDayOfWeek, (tag, dateFormat, firstDayOfWeek) =>
				!string.Equals(tag, initialTag, StringComparison.Ordinal)
				|| dateFormat != initialDateFormat
				|| firstDayOfWeek != initialFirstDayOfWeek)
			.Subscribe(x => this.IsRestartRequired.Value = x)
			.AddTo(this.CompositeDisposable);
	}

	/// <summary>
	/// 日付の形式の選択肢を作ります。表示名は、その形式で書いた見本の日付にします。
	/// </summary>
	/// <param name="stringProvider">文字列プロバイダー</param>
	/// <returns>選択肢。先頭は「自動」</returns>
	private static DateFormatOption[] CreateDateFormatOptions(IStringProvider stringProvider) {
		var automaticCulture = AppCultureResolver.WithoutCustomization(CultureInfo.CurrentCulture);
		return [.. Enum.GetValues<AppDateFormat>().Select(x => {
			var sample = SampleDate.ToString("d", AppCultureResolver.Customize(automaticCulture, x.ToShortDatePattern(), null));
			return new DateFormatOption {
				DateFormat = x,
				DisplayName = x == AppDateFormat.Default ? CreateAutomaticText(stringProvider, sample) : sample,
			};
		})];
	}

	/// <summary>
	/// 週の始まりの曜日の選択肢を作ります。
	/// </summary>
	/// <param name="stringProvider">文字列プロバイダー</param>
	/// <returns>選択肢。先頭は「自動」</returns>
	private static FirstDayOfWeekOption[] CreateFirstDayOfWeekOptions(IStringProvider stringProvider) {
		var format = AppCultureResolver.WithoutCustomization(CultureInfo.CurrentCulture).DateTimeFormat;
		return [
			new FirstDayOfWeekOption { DisplayName = CreateAutomaticText(stringProvider, format.GetDayName(format.FirstDayOfWeek)) },
			.. Enum.GetValues<DayOfWeek>().Select(x => new FirstDayOfWeekOption { DayOfWeek = x, DisplayName = format.GetDayName(x) }),
		];
	}

	/// <summary>
	/// 「自動」の選択肢の表示名を、実際に使われる値を添えて作ります。
	/// </summary>
	/// <param name="stringProvider">文字列プロバイダー</param>
	/// <param name="current">「自動」のときに使われる値</param>
	/// <returns>表示名（例: 自動（日曜日））</returns>
	private static string CreateAutomaticText(IStringProvider stringProvider, string current) {
		return stringProvider.FormatParenthesized(stringProvider.GetString("DateConfig_Automatic"), current);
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

/// <summary>
/// 日付の形式の選択肢
/// </summary>
public sealed class DateFormatOption {
	/// <summary>
	/// 日付の形式
	/// </summary>
	public AppDateFormat DateFormat {
		get;
		init;
	}

	/// <summary>
	/// 表示名
	/// </summary>
	public string DisplayName {
		get;
		init;
	} = string.Empty;

	/// <inheritdoc />
	public override string ToString() {
		return this.DisplayName;
	}
}

/// <summary>
/// 週の始まりの曜日の選択肢
/// </summary>
public sealed class FirstDayOfWeekOption {
	/// <summary>
	/// 週の始まりの曜日。「自動」の場合は <see langword="null"/>
	/// </summary>
	public DayOfWeek? DayOfWeek {
		get;
		init;
	}

	/// <summary>
	/// 表示名
	/// </summary>
	public string DisplayName {
		get;
		init;
	} = string.Empty;

	/// <inheritdoc />
	public override string ToString() {
		return this.DisplayName;
	}
}