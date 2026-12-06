using GenJsonConfig.Attributes;

namespace MediaDeck.Composition.Stores.Config.Model;

/// <summary>
/// サムネイル設定
/// </summary>
[Inject(InjectServiceLifetime.Singleton)]
[GenerateJsonConfigDto]
public class ThumbnailConfigModel {
	/// <summary>
	/// 小さいサムネイル作成サイズ
	/// </summary>
	public ReactiveProperty<int> ThumbnailSize {
		get;
	} = new(300);

	/// <summary>
	/// 画像以外のメディアに対して大きいサムネイルを作成するか
	/// </summary>
	public ReactiveProperty<bool> CreateLargeThumbnail {
		get;
	} = new(true);

	/// <summary>
	/// 大きいサムネイル作成サイズ（長辺上限・PDF生成サイズ）
	/// </summary>
	public ReactiveProperty<int> LargeThumbnailSize {
		get;
	} = new(1920);
}