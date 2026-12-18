using GenJsonConfig.Attributes;

namespace MediaDeck.Composition.Stores.Config.Model;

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
}