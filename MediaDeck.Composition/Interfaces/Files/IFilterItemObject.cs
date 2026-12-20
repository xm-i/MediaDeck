using GenJsonConfig.Attributes;

namespace MediaDeck.Composition.Interfaces.Files;

[GenerateJsonConfigDto]
public interface IFilterItemObject {
	/// <summary>
	/// ログ・デバッグ用の英語の説明。表示言語に合わせないため、画面には出さず、
	/// 画面の表示には <c>FilterItemDisplayHelper</c>（MediaDeck.Core）を使う。
	/// </summary>
	public string DisplayName {
		get;
	}
}