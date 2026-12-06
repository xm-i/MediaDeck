using System.Windows.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace MediaDeck.MediaItemTypes.UI.Base.Controls;

/// <summary>
/// サムネイルピッカー画面下部の共通アクションフッターバー。
/// </summary>
public sealed partial class ThumbnailPickerFooter : UserControl {
	/// <summary>
	/// 左側のメディア固有操作領域のコンテンツの依存関係プロパティ。
	/// </summary>
	public static readonly DependencyProperty LeftContentProperty =
		DependencyProperty.Register(
			nameof(LeftContent),
			typeof(object),
			typeof(ThumbnailPickerFooter),
			new PropertyMetadata(null));

	/// <summary>
	/// 保存コマンドの依存関係プロパティ。
	/// </summary>
	public static readonly DependencyProperty SaveCommandProperty =
		DependencyProperty.Register(
			nameof(SaveCommand),
			typeof(ICommand),
			typeof(ThumbnailPickerFooter),
			new PropertyMetadata(null));

	/// <summary>
	/// 処理中かどうかを示すフラグの依存関係プロパティ。
	/// </summary>
	public static readonly DependencyProperty IsBusyProperty =
		DependencyProperty.Register(
			nameof(IsBusy),
			typeof(bool),
			typeof(ThumbnailPickerFooter),
			new PropertyMetadata(false, OnStatusPropertyChanged));

	/// <summary>
	/// 保存完了状態かどうかを示すフラグの依存関係プロパティ。
	/// </summary>
	public static readonly DependencyProperty IsSavedProperty =
		DependencyProperty.Register(
			nameof(IsSaved),
			typeof(bool),
			typeof(ThumbnailPickerFooter),
			new PropertyMetadata(false, OnStatusPropertyChanged));

	/// <summary>
	/// 左側のメディア固有操作領域のコンテンツを取得または設定します。
	/// </summary>
	public object? LeftContent {
		get {
			return this.GetValue(LeftContentProperty);
		}
		set {
			this.SetValue(LeftContentProperty, value);
		}
	}

	/// <summary>
	/// 保存コマンドを取得または設定します。
	/// </summary>
	public ICommand? SaveCommand {
		get {
			return (ICommand?)this.GetValue(SaveCommandProperty);
		}
		set {
			this.SetValue(SaveCommandProperty, value);
		}
	}

	/// <summary>
	/// 処理中かどうかを取得または設定します。
	/// </summary>
	public bool IsBusy {
		get {
			return (bool)this.GetValue(IsBusyProperty);
		}
		set {
			this.SetValue(IsBusyProperty, value);
		}
	}

	/// <summary>
	/// 保存完了状態かどうかを取得または設定します。
	/// </summary>
	public bool IsSaved {
		get {
			return (bool)this.GetValue(IsSavedProperty);
		}
		set {
			this.SetValue(IsSavedProperty, value);
		}
	}

	/// <summary>
	/// <see cref="ThumbnailPickerFooter"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	public ThumbnailPickerFooter() {
		this.InitializeComponent();
		this.UpdateSavedIndicator();
	}

	private static void OnStatusPropertyChanged(DependencyObject d, DependencyPropertyChangedEventArgs e) {
		if (d is ThumbnailPickerFooter footer) {
			footer.UpdateSavedIndicator();
		}
	}

	private void UpdateSavedIndicator() {
		this.SavedIndicator.Visibility = this.IsSaved && !this.IsBusy
			? Visibility.Visible
			: Visibility.Collapsed;
	}
}