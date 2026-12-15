using MediaDeck.Composition.Interfaces.MediaItemTypes.ViewModels;

namespace MediaDeck.MediaItemTypes.UI.Base.Views;

/// <summary>
/// 選択直後は軽量プレビュー（300px サムネイル等）のみを即座に表示し、
/// 操作停止後の昇格指示で高解像度読み込み（Stage 2）を開始できる詳細プレビューのインターフェース。
/// </summary>
public interface IDeferredDetailPreview {
	/// <summary>
	/// 指定されたアイテムの軽量プレビュー（Stage 1）を即座に表示し、高解像度読み込みは保留します。
	/// </summary>
	/// <param name="item">表示対象のメディアアイテム ViewModel。</param>
	public void ShowStagedPreview(IMediaItemViewModel item);

	/// <summary>
	/// 保留中の高解像度読み込み（Stage 2）を開始します。
	/// </summary>
	public void PromotePreview();
}