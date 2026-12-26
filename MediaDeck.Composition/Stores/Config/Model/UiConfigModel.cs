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

	/// <summary>
	/// 並べ替えを結果上部のツールバーに表示するかどうか（false の場合は左ペインに表示）
	/// </summary>
	public ReactiveProperty<bool> ShowSortInToolbar {
		get;
	} = new(true);

	/// <summary>
	/// グループを結果上部のツールバーに表示するかどうか（false の場合は左ペインに表示）
	/// </summary>
	public ReactiveProperty<bool> ShowGroupInToolbar {
		get;
	} = new(true);

	/// <summary>
	/// フィルターを結果上部のツールバーに表示するかどうか（false の場合は左ペインに表示）
	/// </summary>
	public ReactiveProperty<bool> ShowFilterInToolbar {
		get;
	} = new(true);

	/// <summary>
	/// ファイルを開いた履歴を記録するかどうか（false にしても、それまでの記録は残る）
	/// </summary>
	public ReactiveProperty<bool> RecordViewHistory {
		get;
	} = new(true);

	/// <summary>
	/// 内蔵プレイヤーで、前回やめた位置の続きから動画を再生するかどうか（false の場合は位置の記録もしない）
	/// </summary>
	public ReactiveProperty<bool> ResumeVideoPlayback {
		get;
	} = new(true);

	/// <summary>
	/// グリッドで動画のカードにマウスカーソルを載せたとき、音なしのプレビューを再生するかどうか
	/// </summary>
	public ReactiveProperty<bool> VideoHoverPreview {
		get;
	} = new(true);

	/// <summary>
	/// 詳細ビューアと全画面表示で、数字キーで評価を付けたら次のファイルへ進むかどうか
	/// </summary>
	public ReactiveProperty<bool> AdvanceAfterRating {
		get;
	} = new(false);
}