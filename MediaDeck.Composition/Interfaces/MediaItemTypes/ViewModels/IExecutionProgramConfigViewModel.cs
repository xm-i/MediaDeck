using MediaDeck.Composition.Enum;

namespace MediaDeck.Composition.Interfaces.MediaItemTypes.ViewModels;

/// <summary>
/// 外部プログラムを追加・編集するダイアログの ViewModel インターフェース。
/// 入力した内容は、<see cref="Save"/> を呼ぶまで元の設定に反映しない。
/// </summary>
public interface IExecutionProgramConfigViewModel : IDisposable {
	/// <summary>
	/// メディアタイプ
	/// </summary>
	public MediaType MediaType {
		get;
	}

	/// <summary>
	/// 入力した内容を元の設定に反映します。
	/// </summary>
	public void Save();
}