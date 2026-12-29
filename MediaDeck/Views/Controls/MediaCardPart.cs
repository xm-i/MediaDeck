using MediaDeck.Common.Base;
using MediaDeck.Composition.Interfaces.MediaItemTypes.ViewModels;
using MediaDeck.ViewModels.Panes.ViewerPanes;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace MediaDeck.Views.Controls;

/// <summary>
/// グリッドのカードの部品の基底クラス。表示する項目の設定に合わせて部品を組み立て、ファイルの内容が変わったら表示を更新します。
/// </summary>
/// <remarks>
/// カードはスクロールで使い回されるため、項目の設定が変わらない限り部品は作り直さず、文字だけを書き換えます。
/// </remarks>
public abstract partial class MediaCardPart : Grid {
	/// <summary>
	/// 表示対象のメディアアイテム ViewModel の依存関係プロパティ。
	/// </summary>
	public static readonly DependencyProperty MediaItemProperty =
		DependencyProperty.Register(
			nameof(MediaItem),
			typeof(IMediaItemViewModel),
			typeof(MediaCardPart),
			new PropertyMetadata(null, (d, _) => ((MediaCardPart)d).OnMediaItemChanged()));

	/// <summary>
	/// 表示する項目と並び順の依存関係プロパティ。
	/// </summary>
	public static readonly DependencyProperty LayoutProperty =
		DependencyProperty.Register(
			nameof(Layout),
			typeof(MediaCardLayout),
			typeof(MediaCardPart),
			new PropertyMetadata(null, (d, _) => ((MediaCardPart)d).Rebuild()));

	private readonly SerialDisposable _itemDisposable = new();

	/// <summary>
	/// <see cref="MediaCardPart"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	protected MediaCardPart() {
		this.Loaded += this.OnLoaded;
		this.Unloaded += this.OnUnloaded;
	}

	/// <summary>
	/// 表示対象のメディアアイテム ViewModel を取得または設定します。
	/// </summary>
	public IMediaItemViewModel? MediaItem {
		get {
			return (IMediaItemViewModel?)this.GetValue(MediaItemProperty);
		}

		set {
			this.SetValue(MediaItemProperty, value);
		}
	}

	/// <summary>
	/// 表示する項目と並び順を取得または設定します。
	/// </summary>
	public MediaCardLayout? Layout {
		get {
			return (MediaCardLayout?)this.GetValue(LayoutProperty);
		}

		set {
			this.SetValue(LayoutProperty, value);
		}
	}

	/// <summary>
	/// 表示する項目に合わせて、部品を組み立て直します。
	/// </summary>
	/// <param name="layout">表示する項目と並び順。</param>
	protected abstract void BuildElements(MediaCardLayout layout);

	/// <summary>
	/// 組み立てた部品に、ファイルの内容を反映します。
	/// </summary>
	/// <param name="item">表示対象のメディアアイテム ViewModel。</param>
	/// <param name="layout">表示する項目と並び順。</param>
	protected abstract void UpdateElements(IMediaItemViewModel item, MediaCardLayout layout);

	/// <summary>
	/// 部品を組み立て直して、ファイルの内容を反映します。
	/// </summary>
	protected void Rebuild() {
		if (this.Layout is { } layout) {
			this.BuildElements(layout);
			this.Refresh();
		}
	}

	/// <summary>
	/// 表示対象が変わったときに、表示と変更の購読を切り替えます。
	/// </summary>
	private void OnMediaItemChanged() {
		this.Refresh();
		if (this.IsLoaded) {
			this.SubscribeMediaItem();
		}
	}

	/// <summary>
	/// 表示されたときに、変更の購読を始めます。購読していない間の変更も反映します。
	/// </summary>
	/// <param name="sender">イベント発生元。</param>
	/// <param name="e">イベント引数。</param>
	private void OnLoaded(object sender, RoutedEventArgs e) {
		this.SubscribeMediaItem();
		this.Refresh();
	}

	/// <summary>
	/// 表示されなくなったときに、変更の購読をやめます。
	/// </summary>
	/// <param name="sender">イベント発生元。</param>
	/// <param name="e">イベント引数。</param>
	private void OnUnloaded(object sender, RoutedEventArgs e) {
		// Unloaded は遅れて届くため、すでに表示へ戻っている場合は解除しない（表示中なのに更新されなくなるため）
		if (!this.IsLoaded) {
			this._itemDisposable.Disposable = null;
		}
	}

	/// <summary>
	/// ファイルの内容の変更を購読します。
	/// </summary>
	private void SubscribeMediaItem() {
		this._itemDisposable.Disposable = null;
		if (this.MediaItem is not { } item || IsDisposed(item)) {
			return;
		}
		try {
			this._itemDisposable.Disposable = item.FileModel.Changed.Subscribe(_ => this.Refresh());
		} catch (ObjectDisposedException) {
			// 検索のやり直しで、一覧から外れたファイルが破棄されたあと。まもなく別のファイルに変わる
		}
	}

	/// <summary>
	/// ファイルの内容を反映します。
	/// </summary>
	private void Refresh() {
		if (this.Layout is { } layout && this.MediaItem is { } item && !IsDisposed(item)) {
			this.UpdateElements(item, layout);
		}
	}

	/// <summary>
	/// ViewModel が破棄されているかどうかを判定します。
	/// </summary>
	/// <param name="item">メディアアイテム ViewModel。</param>
	/// <returns>破棄されている場合は <c>true</c>。</returns>
	internal static bool IsDisposed(IMediaItemViewModel item) {
		return item is IDisposableBase { DisposeState: not DisposeState.NotDisposed };
	}
}