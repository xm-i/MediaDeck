using System.ComponentModel;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace MediaDeck.Views;

/// <summary>
/// 指定された型の ViewModel を持つ UserControl の基底クラス。
/// </summary>
/// <typeparam name="T">ViewModel の型。</typeparam>
public abstract class UserControlBase<T> : UserControl, INotifyPropertyChanged where T : class {
	/// <summary>
	/// プロパティ変更イベント。
	/// </summary>
	public event PropertyChangedEventHandler? PropertyChanged;

	/// <summary>
	/// ViewModel 依存関係プロパティを定義します。
	/// ジェネリッククラス内での定義により、型ごとに個別のプロパティが登録されます。
	/// </summary>
	public static readonly DependencyProperty ViewModelProperty =
		DependencyProperty.Register(
			nameof(ViewModel),
			typeof(T),
			typeof(UserControlBase<T>),
			new PropertyMetadata(null, OnViewModelPropertyChanged));

	/// <summary>
	/// ViewModel を取得または設定します。
	/// </summary>
	public T? ViewModel {
		get {
			return (T?)this.GetValue(ViewModelProperty);
		}

		set {
			this.SetValue(ViewModelProperty, value);
		}
	}

	/// <summary>
	/// <see cref="FrameworkElement.Unloaded"/> の処理中に、この要素がすでに表示へ戻っているかどうかを取得します。
	/// Unloaded は遅れて届くため、要素が一度外れてすぐに戻ると Loaded のあとに届くことがあります。
	/// <c>true</c> の場合に購読を解除すると、表示中なのに変更が反映されなくなるため、解除の処理を行わないでください。
	/// </summary>
	protected bool IsUnloadedEventStale {
		get {
			return this.IsLoaded;
		}
	}

	/// <summary>
	/// <see cref="UserControlBase{T}"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	protected UserControlBase() {
		this.DataContextChanged += this.OnDataContextChanged;
	}

	private void OnDataContextChanged(FrameworkElement sender, DataContextChangedEventArgs args) {
		var newVm = this.DataContext as T;
		if (!ReferenceEquals(this.ViewModel, newVm)) {
			this.ViewModel = newVm;
		}
	}

	private static void OnViewModelPropertyChanged(DependencyObject d, DependencyPropertyChangedEventArgs e) {
		if (d is UserControlBase<T> control) {
			var newValue = e.NewValue as T;

			// DataContext を同期する（null 時はローカル値を設定せず継承状態を維持/回復させる）
			if (!ReferenceEquals(control.DataContext, newValue)) {
				if (newValue == null) {
					control.ClearValue(FrameworkElement.DataContextProperty);
				} else {
					control.DataContext = newValue;
				}
			}

			// プロパティ変更通知を発火する
			control.RaisePropertyChanged(nameof(control.ViewModel));

			// 仮想メソッドを呼び出す
			control.OnViewModelChanged(e.OldValue as T, newValue);
		}
	}

	/// <summary>
	/// ViewModel が変更されたときに呼び出されます。派生クラスでオーバーライドして処理を追加します。
	/// </summary>
	/// <param name="oldViewModel">変更前の ViewModel。</param>
	/// <param name="newViewModel">変更後の ViewModel。</param>
	protected virtual void OnViewModelChanged(T? oldViewModel, T? newViewModel) {
		// 派生クラスでのオーバーライド用のフックメソッド
	}

	/// <summary>
	/// 派生クラスから任意のプロパティ変更通知を発火します。
	/// </summary>
	/// <param name="propertyName">変更されたプロパティ名。</param>
	protected void RaisePropertyChanged(string propertyName) {
		this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
	}
}