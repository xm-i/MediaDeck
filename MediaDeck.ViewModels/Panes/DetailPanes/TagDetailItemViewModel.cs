using MediaDeck.Common.Base;
using MediaDeck.Composition.Interfaces;
using MediaDeck.Core.Primitives;
using MediaDeck.ViewModels.Tags;

namespace MediaDeck.ViewModels.Panes.DetailPanes;

/// <summary>
/// タグ詳細ペインに表示する個別タグチップの ViewModel。
/// </summary>
public class TagDetailItemViewModel : ViewModelBase {
	private readonly IStringProvider _stringProvider;

	/// <summary>
	/// <see cref="TagDetailItemViewModel"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="tagPair">タグと選択アイテムへの付与数のペア</param>
	/// <param name="targetFileCount">現在選択中の対象ファイル総数</param>
	/// <param name="colorIndex">カテゴリに対応するカラーインデックス (0〜6)</param>
	/// <param name="categoryName">所属カテゴリ名</param>
	/// <param name="stringProvider">文字列リソースプロバイダー</param>
	public TagDetailItemViewModel(
		ValueCountPair<TagViewModel> tagPair,
		int targetFileCount,
		int colorIndex,
		string categoryName,
		IStringProvider stringProvider) {
		this._stringProvider = stringProvider;
		this.TagPair = tagPair;
		this.Tag = tagPair.Value.AddTo(this.CompositeDisposable);
		this.AssignedCount = tagPair.Count;
		this.TargetFileCount = targetFileCount;
		this.ColorIndex = colorIndex;

		this.CategoryName = new BindableReactiveProperty<string>(categoryName).AddTo(this.CompositeDisposable);
		this.ToolTipText = new BindableReactiveProperty<string>(string.Empty).AddTo(this.CompositeDisposable);
		this.RemoveToolTip = new BindableReactiveProperty<string>(string.Empty).AddTo(this.CompositeDisposable);

		this.Tag.TagName.Subscribe(_ => this.UpdateToolTipText()).AddTo(this.CompositeDisposable);
		this.Tag.Detail.Subscribe(_ => this.UpdateToolTipText()).AddTo(this.CompositeDisposable);
		this.Tag.UsageCount.Subscribe(_ => this.UpdateToolTipText()).AddTo(this.CompositeDisposable);
		this.CategoryName.Subscribe(_ => this.UpdateToolTipText()).AddTo(this.CompositeDisposable);

		this.UpdateToolTipText();
	}

	/// <summary>
	/// 既存コマンド互換用のタグ・件数ペアを取得します。
	/// </summary>
	public ValueCountPair<TagViewModel> TagPair {
		get;
	}

	/// <summary>
	/// タグの ViewModel を取得します。
	/// </summary>
	public TagViewModel Tag {
		get;
	}

	/// <summary>
	/// 選択中ファイルのうち、このタグが付与されている件数を取得します。
	/// </summary>
	public int AssignedCount {
		get;
	}

	/// <summary>
	/// 現在選択中のファイル総数を取得します。
	/// </summary>
	public int TargetFileCount {
		get;
	}

	/// <summary>
	/// 複数選択時に一部ファイルのみに付与されているかどうかを取得します。
	/// </summary>
	public bool IsPartial {
		get {
			return this.TargetFileCount > 1 && this.AssignedCount < this.TargetFileCount;
		}
	}

	/// <summary>
	/// チップの不透明度を取得します（一部付与時は視覚的に区別するため控えめに表示）。
	/// </summary>
	public double ChipOpacity {
		get {
			return this.IsPartial ? 0.78 : 1.0;
		}
	}

	/// <summary>
	/// 一部付与時の選択中付与数バッジ表示テキストを取得します（例: "2"）。
	/// </summary>
	public string PartialCountText {
		get {
			return this.AssignedCount.ToString();
		}
	}

	/// <summary>
	/// カテゴリに対応するカラーインデックス (0 = 未設定, 1〜6 = カテゴリカラー) を取得します。
	/// </summary>
	public int ColorIndex {
		get;
	}

	/// <summary>
	/// 所属カテゴリ名を取得します。
	/// </summary>
	public BindableReactiveProperty<string> CategoryName {
		get;
	}

	/// <summary>
	/// ツールチップに表示する詳細テキストを取得します。
	/// </summary>
	public BindableReactiveProperty<string> ToolTipText {
		get;
	}

	/// <summary>
	/// タグを外すボタンのツールチップ・読み上げ名を取得します。
	/// </summary>
	public BindableReactiveProperty<string> RemoveToolTip {
		get;
	}

	/// <summary>
	/// タグ名・カテゴリ・使用数・説明・操作ヒントからツールチップ文字列を再構築します。
	/// </summary>
	private void UpdateToolTipText() {
		var lines = new List<string> {
			this.Tag.TagName.Value,
			this._stringProvider.GetString("Details_TagToolTip_CategoryFormat", this.CategoryName.Value)
		};

		if (this.TargetFileCount > 1) {
			lines.Add(this._stringProvider.GetString("Details_TagToolTip_AssignedCountFormat", this.AssignedCount, this.TargetFileCount));
		}

		lines.Add(this._stringProvider.GetPluralString("Details_TagToolTip_UsageCountFormat", this.Tag.UsageCount.Value));

		if (!string.IsNullOrWhiteSpace(this.Tag.Detail.Value)) {
			lines.Add(this.Tag.Detail.Value);
		}

		lines.Add(this._stringProvider.GetString("Details_TagToolTip_Hint"));

		this.ToolTipText.Value = string.Join(Environment.NewLine, lines);
		this.RemoveToolTip.Value = this._stringProvider.GetString("DisplayItems_RemoveFormat", this.Tag.TagName.Value);
	}
}