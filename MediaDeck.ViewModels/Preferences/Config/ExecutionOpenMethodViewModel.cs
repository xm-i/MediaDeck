using MediaDeck.Common.Base;

namespace MediaDeck.ViewModels.Preferences.Config;

/// <summary>
/// 既定の開き方として選べるもの 1 つ分の ViewModel。MediaDeck の中で開く方法か、外部プログラム（<see cref="ExecutionProgramViewModel"/>）を表す。
/// </summary>
public class ExecutionOpenMethodViewModel : ViewModelBase {
	/// <summary>
	/// <see cref="ExecutionOpenMethodViewModel"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="displayName">表示名。</param>
	public ExecutionOpenMethodViewModel(string displayName) {
		this.DisplayName = new BindableReactiveProperty<string>(displayName).AddTo(this.CompositeDisposable);
	}

	/// <summary>
	/// 表示名
	/// </summary>
	public BindableReactiveProperty<string> DisplayName {
		get;
	}

	/// <summary>
	/// 表示名を返します。スクリーンリーダーは、選択欄の項目の名前としてこの文字列を読み上げます。
	/// </summary>
	/// <returns>表示名。</returns>
	public override string ToString() {
		return this.DisplayName.Value;
	}
}