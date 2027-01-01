using MediaDeck.Common.Base;
using MediaDeck.Composition.Enum;

namespace MediaDeck.ViewModels.CustomProperties;

/// <summary>
/// カスタムプロパティ管理画面の、値がなくても入力欄を表示するメディアの種類 1 つの ViewModel。
/// </summary>
public class CustomPropertyInputMediaTypeViewModel : ViewModelBase {
	/// <summary>
	/// <see cref="CustomPropertyInputMediaTypeViewModel"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="mediaType">メディアの種類</param>
	/// <param name="displayName">画面に出す名前</param>
	/// <param name="isSelected">選ばれているか否か</param>
	public CustomPropertyInputMediaTypeViewModel(MediaType mediaType, string displayName, bool isSelected) {
		this.MediaType = mediaType;
		this.DisplayName = displayName;
		this.IsSelected = new BindableReactiveProperty<bool>(isSelected).AddTo(this.CompositeDisposable);
	}

	/// <summary>
	/// メディアの種類を取得します。
	/// </summary>
	public MediaType MediaType {
		get;
	}

	/// <summary>
	/// 画面に出す名前を取得します。
	/// </summary>
	public string DisplayName {
		get;
	}

	/// <summary>
	/// 選ばれているかどうかを取得します。
	/// </summary>
	public BindableReactiveProperty<bool> IsSelected {
		get;
	}
}