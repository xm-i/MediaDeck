using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace MediaDeck.MediaItemTypes.UI.Base.Controls;

/// <summary>
/// 一括サムネイル再生成の設定で、サムネイルにする場所を番号で指定するか、ファイルごとにランダムに選ぶかを切り替える行。
/// 件数のあるメディア種別（PDF・アーカイブ・フォルダグループ）で共通に使います。
/// </summary>
public sealed partial class BulkThumbnailModeSelector : UserControl {
	/// <summary>
	/// 一覧での「ランダム」の位置。
	/// </summary>
	private const int RandomIndex = 1;

	/// <summary>
	/// ファイルごとにランダムに選ぶかどうかの依存関係プロパティ。
	/// </summary>
	public static readonly DependencyProperty IsRandomProperty =
		DependencyProperty.Register(
			nameof(IsRandom),
			typeof(bool),
			typeof(BulkThumbnailModeSelector),
			new PropertyMetadata(false, OnIsRandomChanged));

	/// <summary>
	/// ファイルごとにランダムに選ぶかどうかを取得または設定します。
	/// </summary>
	public bool IsRandom {
		get {
			return (bool)this.GetValue(IsRandomProperty);
		}
		set {
			this.SetValue(IsRandomProperty, value);
		}
	}

	/// <summary>
	/// <see cref="BulkThumbnailModeSelector"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	public BulkThumbnailModeSelector() {
		this.InitializeComponent();
	}

	private static void OnIsRandomChanged(DependencyObject d, DependencyPropertyChangedEventArgs e) {
		if (d is BulkThumbnailModeSelector selector) {
			selector.ModeComboBox.SelectedIndex = selector.IsRandom ? RandomIndex : 0;
		}
	}

	private void ModeComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e) {
		// 項目を作っている途中は、選択がない状態（-1）で通知されることがある
		if (sender is ComboBox { SelectedIndex: >= 0 } comboBox) {
			this.IsRandom = comboBox.SelectedIndex == RandomIndex;
		}
	}
}