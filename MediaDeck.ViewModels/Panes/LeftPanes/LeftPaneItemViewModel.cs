using MediaDeck.Common.Base;

namespace MediaDeck.ViewModels.Panes.LeftPanes;

/// <summary>
/// 左端のアイコンの列に並べる 1 項目の ViewModel。
/// 押すと、対応するペインを左ペインに開きます。すでに開いているときは閉じます。
/// </summary>
public class LeftPaneItemViewModel : ViewModelBase {
	/// <summary>
	/// <see cref="LeftPaneItemViewModel"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="name">ペインの表示名。</param>
	/// <param name="iconGlyph">アイコン（Segoe Fluent Icons のグリフ文字）。</param>
	/// <param name="startsSection">上の項目との間に区切り線を引くかどうか。</param>
	/// <param name="isOpen">ペインを左ペインに開いているかどうか。</param>
	/// <param name="activeCount">アイコンに重ねて出す、今効いているものの数。0 のときは出しません。</param>
	/// <param name="openToolTip">閉じているときのツールチップ。</param>
	/// <param name="closeToolTip">開いているときのツールチップ。</param>
	/// <param name="toggle">押したときに、開閉を切り替える処理。</param>
	public LeftPaneItemViewModel(
		string name,
		string iconGlyph,
		bool startsSection,
		Observable<bool> isOpen,
		Observable<int> activeCount,
		string openToolTip,
		string closeToolTip,
		Action toggle) {
		this.Name = name;
		this.IconGlyph = iconGlyph;
		this.StartsSection = startsSection;
		this.IsOpen = isOpen.ToBindableReactiveProperty().AddTo(this.CompositeDisposable);
		this.ActiveCount = activeCount.ToBindableReactiveProperty().AddTo(this.CompositeDisposable);
		this.ToolTip = this.IsOpen
			.Select(x => x ? closeToolTip : openToolTip)
			.ToBindableReactiveProperty(openToolTip)
			.AddTo(this.CompositeDisposable);
		this.ToggleCommand = new ReactiveCommand().AddTo(this.CompositeDisposable);
		this.ToggleCommand.Subscribe(_ => toggle()).AddTo(this.CompositeDisposable);
	}

	/// <summary>
	/// ペインの表示名を取得します。
	/// </summary>
	public string Name {
		get;
	}

	/// <summary>
	/// アイコン（Segoe Fluent Icons のグリフ文字）を取得します。
	/// </summary>
	public string IconGlyph {
		get;
	}

	/// <summary>
	/// 上の項目との間に区切り線を引くかどうかを取得します。
	/// </summary>
	public bool StartsSection {
		get;
	}

	/// <summary>
	/// ペインを左ペインに開いているかどうかを取得します。左ペインを隠しているときは、どの項目も <c>false</c> です。
	/// </summary>
	public BindableReactiveProperty<bool> IsOpen {
		get;
	}

	/// <summary>
	/// アイコンに重ねて出す、今効いているものの数を取得します。ペインを閉じていても、フィルターが効いていることに気付けるようにするためのものです。
	/// </summary>
	public BindableReactiveProperty<int> ActiveCount {
		get;
	}

	/// <summary>
	/// ツールチップの文言を取得します。押すとどうなるかを伝えます。
	/// </summary>
	public BindableReactiveProperty<string> ToolTip {
		get;
	}

	/// <summary>
	/// ペインの開閉を切り替えるコマンドを取得します。
	/// </summary>
	public ReactiveCommand ToggleCommand {
		get;
	}
}