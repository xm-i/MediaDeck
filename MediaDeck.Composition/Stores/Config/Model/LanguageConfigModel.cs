using GenJsonConfig.Attributes;
using MediaDeck.Composition.Enum;

namespace MediaDeck.Composition.Stores.Config.Model;

/// <summary>
/// 表示言語と、言語や地域によって変わる日付の表示の設定。どの項目も、アプリの再起動後に反映されます。
/// </summary>
[Inject(InjectServiceLifetime.Singleton)]
[GenerateJsonConfigDto]
public class LanguageConfigModel {
	/// <summary>
	/// アプリの表示言語タグ (BCP-47)。
	/// 空文字列の場合はシステムの既定言語を使用します。
	/// 例: "ja-JP", "en-US", "zh-CN"
	/// </summary>
	public ReactiveProperty<string> Language {
		get;
	} = new(string.Empty);

	/// <summary>
	/// 日付の形式。
	/// </summary>
	public ReactiveProperty<AppDateFormat> DateFormat {
		get;
	} = new(AppDateFormat.Default);

	/// <summary>
	/// 週の始まりの曜日。<see langword="null"/> の場合は、表示言語と Windows の地域設定に合わせます。
	/// </summary>
	public ReactiveProperty<DayOfWeek?> FirstDayOfWeek {
		get;
	} = new((DayOfWeek?)null);
}