using MediaDeck.ViewModels.Dialogs;

namespace MediaDeck.ViewModels.Panes.DetailPanes;

/// <summary>
/// メタデータの一覧に並べた項目への操作。
/// </summary>
public interface IMetadataItemActions {
	/// <summary>
	/// 指定したメタデータ項目の値をクリップボードへコピーします。一覧で省略しているときも、全文をコピーします。
	/// </summary>
	/// <param name="item">対象のメタデータ項目。</param>
	public void CopyMetadata(MetadataDetailItem item);

	/// <summary>
	/// 指定したメタデータ項目の全文を表示するダイアログの ViewModel を作ります。
	/// </summary>
	/// <param name="item">対象のメタデータ項目。</param>
	/// <returns>ダイアログの ViewModel。破棄は呼び出し元で行います。</returns>
	public MetadataValueDialogViewModel CreateMetadataValueDialogViewModel(MetadataDetailItem item);
}