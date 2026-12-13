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
	/// <param name="highlight">グループ内の他のファイルと比べて強調する項目</param>
	public DuplicateFileItemViewModel(IMediaItemModel model, IMediaItemViewModel item, DuplicateFileHighlight highlight) {
		this.Item = item;
		this.Highlight = highlight;
		this.FileName = Path.GetFileName(model.FilePath);
		this.DirectoryPath = model.DirectoryPath;
		this.ResolutionText = model.Resolution?.ToString() ?? "-";
		this.ModifiedTime = model.ModifiedTime;
		this.Rate = model.Rate;
		this.TagCount = model.Tags.Count;
		this.UsageCount = model.UsageCount;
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

	/// <summary>
	/// グループ内の他のファイルと比べて強調する項目
	/// </summary>
	public DuplicateFileHighlight Highlight {
		get;
	}

	/// <summary>
	/// ファイル名
	/// </summary>
	public string FileName {
		get;
	}

	/// <summary>
	/// ファイルのあるフォルダーのパス
	/// </summary>
	public string DirectoryPath {
		get;
	}

	/// <summary>
	/// 解像度の表示文字列。解像度が無いファイルは "-"
	/// </summary>
	public string ResolutionText {
		get;
	}

	/// <summary>
	/// 更新日時
	/// </summary>
	public DateTime ModifiedTime {
		get;
	}

	/// <summary>
	/// 評価
	/// </summary>
	public int Rate {
		get;
	}

	/// <summary>
	/// タグ数
	/// </summary>
	public int TagCount {
		get;
	}

	/// <summary>
	/// 使用回数
	/// </summary>
	public int UsageCount {
		get;
	}

	/// <summary>
	/// 評価がグループ内で最も高いかどうか
	/// </summary>
	public bool IsRateBest {
		get {
			return this.Highlight.IsRateBest;
		}
	}

	/// <summary>
	/// タグ数がグループ内で最も多いかどうか
	/// </summary>
	public bool IsTagCountBest {
		get {
			return this.Highlight.IsTagCountBest;
		}
	}

	/// <summary>
	/// 使用回数がグループ内で最も多いかどうか
	/// </summary>
	public bool IsUsageCountBest {
		get {
			return this.Highlight.IsUsageCountBest;
		}
	}

	/// <summary>
	/// 更新日時がグループ内で最も古いかどうか
	/// </summary>
	public bool IsOldestModified {
		get {
			return this.Highlight.IsOldestModified;
		}
	}
}