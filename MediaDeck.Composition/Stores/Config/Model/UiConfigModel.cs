using GenJsonConfig.Attributes;

namespace MediaDeck.Composition.Stores.Config.Model;

/// <summary>
/// UI操作・表示に関する設定モデル
/// </summary>
[Inject(InjectServiceLifetime.Singleton)]
[GenerateJsonConfigDto]
public class UiConfigModel {
	/// <summary>
	/// タブに閉じるボタンを表示するかどうか
	/// </summary>
	public ReactiveProperty<bool> ShowTabCloseButton {
		get;
	} = new(true);
}