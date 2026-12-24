using System.Globalization;
using MediaDeck.Common.Base;
using MediaDeck.Common.Utilities;
using MediaDeck.Composition.Interfaces.MediaItemTypes.ViewModels;
using MediaDeck.Composition.Objects;

namespace MediaDeck.ViewModels.ImageComparison;

/// <summary>
/// 並べて比較する画像 1 枚分の ViewModel。
/// ファイル ViewModel は呼び出し元（一覧など）のものを借りて使うため、このインスタンスでは破棄しません。
/// </summary>
public class ImageComparisonItemViewModel : ViewModelBase {
	/// <summary>
	/// 値がないときの表示。
	/// </summary>
	private const string NoValueText = "-";

	/// <summary>
	/// <see cref="ImageComparisonItemViewModel"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="item">比較する画像のファイル ViewModel。</param>
	public ImageComparisonItemViewModel(IMediaItemViewModel item) {
		ArgumentNullException.ThrowIfNull(item);
		var model = item.FileModel;
		this.Item = item;
		this.FileName = Path.GetFileName(item.FilePath);
		this.Resolution = model.Resolution ?? default;
		this.ResolutionText = model.Resolution?.ToString() ?? NoValueText;
		this.FileSize = model.FileSize;
		this.FileSizeText = StringUtility.LongToFileSize(model.FileSize);
		// 続けて撮った画像を見分けられるよう、秒まで出す
		this.TakenTimeText = model.TakenTime?.ToString("G", CultureInfo.CurrentCulture) ?? NoValueText;
		this.IsActive = new BindableReactiveProperty<bool>(false).AddTo(this.CompositeDisposable);
		this.IsLargestResolution = new BindableReactiveProperty<bool>(false).AddTo(this.CompositeDisposable);
		this.IsLargestFileSize = new BindableReactiveProperty<bool>(false).AddTo(this.CompositeDisposable);
	}

	/// <summary>
	/// 比較する画像のファイル ViewModel を取得します。
	/// </summary>
	public IMediaItemViewModel Item {
		get;
	}

	/// <summary>
	/// ファイル名を取得します。
	/// </summary>
	public string FileName {
		get;
	}

	/// <summary>
	/// 解像度を取得します。分からない場合は 0×0 です。
	/// </summary>
	public ComparableSize Resolution {
		get;
	}

	/// <summary>
	/// 解像度の表示文字列を取得します。
	/// </summary>
	public string ResolutionText {
		get;
	}

	/// <summary>
	/// ファイルサイズを取得します。
	/// </summary>
	public long FileSize {
		get;
	}

	/// <summary>
	/// ファイルサイズの表示文字列を取得します。
	/// </summary>
	public string FileSizeText {
		get;
	}

	/// <summary>
	/// 撮影日時の表示文字列を取得します。
	/// </summary>
	public string TakenTimeText {
		get;
	}

	/// <summary>
	/// 縦横比（幅 ÷ 高さ）を取得します。解像度が分からない場合は正方形とみなします。
	/// </summary>
	public double AspectRatio {
		get {
			return this.Resolution is { Width: > 0, Height: > 0 } size ? size.Width / size.Height : 1;
		}
	}

	/// <summary>
	/// 評価やタグ付けの対象になっているかどうかを取得します。
	/// </summary>
	public BindableReactiveProperty<bool> IsActive {
		get;
	}

	/// <summary>
	/// 解像度が、比較している画像の中でいちばん大きいかどうかを取得します。
	/// </summary>
	public BindableReactiveProperty<bool> IsLargestResolution {
		get;
	}

	/// <summary>
	/// ファイルサイズが、比較している画像の中でいちばん大きいかどうかを取得します。
	/// </summary>
	public BindableReactiveProperty<bool> IsLargestFileSize {
		get;
	}
}