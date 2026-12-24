using System.Diagnostics.CodeAnalysis;
using MediaDeck.Common.Base;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces.MediaItemTypes.ViewModels;
using MediaDeck.ViewModels.Panes.ViewerPanes;
using MediaDeck.ViewModels.Tools;

namespace MediaDeck.ViewModels.ImageComparison;

/// <summary>
/// 画像を並べて比較する画面の ViewModel。
/// 並べる画像、評価やタグ付けの対象の切り替え、候補の絞り込みを受け持ちます。
/// 一覧やタブには依存せず、比較する画像は <see cref="Start"/> で受け取ります。
/// </summary>
[Inject(InjectServiceLifetime.Scoped)]
public class ImageComparisonViewModel : ViewModelBase {
	/// <summary>
	/// 比較できる画像の最小の枚数。
	/// </summary>
	public const int MinImageCount = 2;

	/// <summary>
	/// 比較できる画像の最大の枚数。
	/// </summary>
	public const int MaxImageCount = 4;

	private readonly RateShortcutViewModel _rateShortcut;
	private readonly ObservableList<ImageComparisonItemViewModel> _items = [];

	/// <summary>
	/// <see cref="ImageComparisonViewModel"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="rateShortcut">数字キーで評価を付ける操作の ViewModel。</param>
	public ImageComparisonViewModel(RateShortcutViewModel rateShortcut) {
		this._rateShortcut = rateShortcut;
		this.Items = this._items
			.ToNotifyCollectionChanged(SynchronizationContextCollectionEventDispatcher.Current)
			.AddTo(this.CompositeDisposable);
		this.IsComparing = new BindableReactiveProperty<bool>(false).AddTo(this.CompositeDisposable);
		this.IsViewLinked = new BindableReactiveProperty<bool>(true).AddTo(this.CompositeDisposable);
		this.ActiveItem = new BindableReactiveProperty<ImageComparisonItemViewModel?>(null).AddTo(this.CompositeDisposable);
		this.ActiveItem
			.Subscribe(active => {
				foreach (var item in this._items) {
					item.IsActive.Value = ReferenceEquals(item, active);
				}
			})
			.AddTo(this.CompositeDisposable);
	}

	/// <summary>
	/// 比較している画像の一覧を取得します。
	/// </summary>
	public INotifyCollectionChangedSynchronizedViewList<ImageComparisonItemViewModel> Items {
		get;
	}

	/// <summary>
	/// 比較しているかどうかを取得します。
	/// </summary>
	public BindableReactiveProperty<bool> IsComparing {
		get;
	}

	/// <summary>
	/// 画像の拡大・移動を連動させるかどうかを取得します。比較を始めるたびにオンに戻ります。
	/// </summary>
	public BindableReactiveProperty<bool> IsViewLinked {
		get;
	}

	/// <summary>
	/// 評価やタグ付けの対象になっている画像を取得します。比較していないときは <c>null</c> です。
	/// </summary>
	public BindableReactiveProperty<ImageComparisonItemViewModel?> ActiveItem {
		get;
	}

	/// <summary>
	/// 並べて比較できる組み合わせ（パスを持つ画像が 2～4 枚）かどうかを判定します。
	/// </summary>
	/// <param name="files">比較するファイル。</param>
	/// <returns>比較できる場合は <c>true</c>。</returns>
	public static bool CanCompare([NotNullWhen(true)] IReadOnlyCollection<IMediaItemViewModel>? files) {
		return files is { Count: >= MinImageCount and <= MaxImageCount }
			&& files.All(x => x.MediaType == MediaType.Image && !string.IsNullOrWhiteSpace(x.FilePath));
	}

	/// <summary>
	/// 画像を並べて比較を始めます。比較できない組み合わせの場合は何もしません。
	/// </summary>
	/// <param name="files">比較する画像。渡した順に並べます。</param>
	public void Start(IReadOnlyCollection<IMediaItemViewModel> files) {
		if (!CanCompare(files)) {
			return;
		}
		this.End();
		this._items.AddRange(files.Select(x => new ImageComparisonItemViewModel(x)));
		this.UpdateLargestMarks();
		this.IsViewLinked.Value = true;
		this.ActiveItem.Value = this._items[0];
		this.IsComparing.Value = true;
	}

	/// <summary>
	/// 比較を終えます。
	/// </summary>
	public void End() {
		// 画像の表示を先に片付けてから、表示に使っていたデータを破棄する
		this.IsComparing.Value = false;
		this.ActiveItem.Value = null;
		var items = this._items.ToArray();
		this._items.Clear();
		foreach (var item in items) {
			item.Dispose();
		}
	}

	/// <summary>
	/// 評価やタグ付けの対象を切り替えます。
	/// </summary>
	/// <param name="item">対象にする画像。</param>
	public void Activate(ImageComparisonItemViewModel item) {
		if (this._items.Contains(item)) {
			this.ActiveItem.Value = item;
		}
	}

	/// <summary>
	/// 評価やタグ付けの対象を、並んでいる順に前後へ移動します。端より先へは移動しません。
	/// </summary>
	/// <param name="offset">移動する枚数。負の値なら前へ移動します。</param>
	public void MoveActive(int offset) {
		if (this.ActiveItem.Value is not { } active || this._items.IndexOf(active) is not (>= 0 and var index)) {
			return;
		}
		this.ActiveItem.Value = this._items[Math.Clamp(index + offset, 0, this._items.Count - 1)];
	}

	/// <summary>
	/// 対象の画像に評価を付けます。
	/// </summary>
	/// <param name="rate">付ける評価。</param>
	/// <returns>画面に出す結果。対象の画像がない場合は <c>null</c>。</returns>
	public RateFeedback? ApplyRate(int rate) {
		return this.ActiveItem.Value is { } active ? this._rateShortcut.Apply([active.Item], rate) : null;
	}

	/// <summary>
	/// 画像を比較から外します。ファイルや一覧の選択は変えません。
	/// 最後の 1 枚になっても、確認できるよう表示したままにし、その 1 枚も外したら比較を終えます。
	/// </summary>
	/// <param name="item">外す画像。</param>
	public void Remove(ImageComparisonItemViewModel item) {
		if (this._items.Contains(item)) {
			this.RemoveItem(item);
		}
	}

	/// <summary>
	/// 画像を比較から外します。対象の画像を外した場合は、同じ位置に来る画像（最後を外した場合はその前の画像）を対象にします。
	/// </summary>
	/// <param name="item">外す画像。</param>
	private void RemoveItem(ImageComparisonItemViewModel item) {
		if (this._items.Count <= 1) {
			this.End();
			return;
		}
		var index = this._items.IndexOf(item);
		this._items.RemoveAt(index);
		if (ReferenceEquals(this.ActiveItem.Value, item)) {
			this.ActiveItem.Value = this._items[Math.Min(index, this._items.Count - 1)];
		}
		this.UpdateLargestMarks();
		item.Dispose();
	}

	/// <summary>
	/// いちばん大きい解像度とファイルサイズに印を付け直します。
	/// </summary>
	private void UpdateLargestMarks() {
		var resolutions = DuplicateFileHighlighter.MarkLargest(this._items.Select(x => x.Resolution).ToArray());
		var fileSizes = DuplicateFileHighlighter.MarkLargest(this._items.Select(x => x.FileSize).ToArray());
		for (var i = 0; i < this._items.Count; i++) {
			this._items[i].IsLargestResolution.Value = resolutions[i];
			this._items[i].IsLargestFileSize.Value = fileSizes[i];
		}
	}

	/// <inheritdoc/>
	protected override void Dispose(bool disposing) {
		if (disposing) {
			foreach (var item in this._items) {
				item.Dispose();
			}
		}
		base.Dispose(disposing);
	}
}