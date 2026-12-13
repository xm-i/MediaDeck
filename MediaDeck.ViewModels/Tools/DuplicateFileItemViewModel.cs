using MediaDeck.Common.Base;
using MediaDeck.Composition.Interfaces.MediaItemTypes.Models;
using MediaDeck.Composition.Interfaces.MediaItemTypes.ViewModels;

namespace MediaDeck.ViewModels.Tools;

/// <summary>
/// 重複ファイル検出画面に表示する 1 ファイル分の ViewModel。
/// ファイルモデルとファイル ViewModel の寿命をまとめて管理し、このインスタンスの破棄時に両方を破棄します。
/// </summary>
public class DuplicateFileItemViewModel : ViewModelBase {
	/// <summary>
	/// <see cref="DuplicateFileItemViewModel"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="model">ファイルモデル。このインスタンスが破棄の責任を持ちます。</param>
	/// <param name="item">ファイル ViewModel。このインスタンスが破棄の責任を持ちます。</param>
	public DuplicateFileItemViewModel(IMediaItemModel model, IMediaItemViewModel item) {
		this.Item = item;
		// ViewModel はモデルを参照するため、ViewModel を先に破棄する
		if (item is IDisposable disposableItem) {
			disposableItem.AddTo(this.CompositeDisposable);
		}
		model.AddTo(this.CompositeDisposable);
	}

	/// <summary>
	/// ファイル ViewModel
	/// </summary>
	public IMediaItemViewModel Item {
		get;
	}
}