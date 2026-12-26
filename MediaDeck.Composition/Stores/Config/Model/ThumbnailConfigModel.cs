using GenJsonConfig.Attributes;
using MediaDeck.Composition.Enum;

namespace MediaDeck.Composition.Stores.Config.Model;

/// <summary>
/// サムネイル設定
/// </summary>
[Inject(InjectServiceLifetime.Singleton)]
[GenerateJsonConfigDto]
public class ThumbnailConfigModel {
	/// <summary>
	/// 縦横比が枠と違うサムネイルを、一覧の枠にどう合わせるか
	/// </summary>
	public ReactiveProperty<ThumbnailFitMode> FitMode {
		get;
	} = new(ThumbnailFitMode.Contain);

	/// <summary>
	/// 枠より小さい画像と動画を拡大せず、元の大きさ（1 ピクセルを画面の 1 ピクセル）で表示するか
	/// </summary>
	public ReactiveProperty<bool> DisableEnlargement {
		get;
	} = new(false);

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