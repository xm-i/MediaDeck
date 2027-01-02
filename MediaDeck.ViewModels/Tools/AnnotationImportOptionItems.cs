using System.Globalization;
using MediaDeck.Common.Base;
using MediaDeck.Core.Services.AnnotationImport;

namespace MediaDeck.ViewModels.Tools;

/// <summary>
/// 付ける評価とタグを選ぶ一覧に並べるもの（見出しか、選ぶものの行）。
/// </summary>
public interface IAnnotationImportOptionItem;

/// <summary>
/// 付ける評価とタグを選ぶ一覧の見出し。
/// </summary>
/// <param name="Title">見出し</param>
/// <param name="Description">説明。ない場合は空</param>
public sealed record AnnotationImportOptionHeader(string Title, string Description) : IAnnotationImportOptionItem {
	/// <summary>
	/// 読み上げで使う、一覧の項目の名前を返します。
	/// </summary>
	/// <returns>見出し</returns>
	public override string ToString() {
		return this.Title;
	}
}

/// <summary>
/// 付けるかどうかを選ぶ、評価かタグ 1 つ分の行。選んでいるファイルのうち、付けられるファイルすべてにまとめて反映します。
/// </summary>
public sealed class AnnotationImportOptionViewModel : ViewModelBase, IAnnotationImportOptionItem {
	private readonly IReadOnlyList<AnnotationImportFileViewModel> _files;

	/// <summary>付けるタグ。評価の行の場合は <c>null</c></summary>
	private readonly AnnotationTag? _tag;

	/// <summary>
	/// <see cref="AnnotationImportOptionViewModel"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="tag">付けるタグ。評価の行の場合は <c>null</c></param>
	/// <param name="files">付けられるファイル</param>
	/// <param name="title">評価かタグの表示</param>
	/// <param name="detail">タグの上の階層など、見分けるための表示</param>
	/// <param name="showsFileCount">付けられるファイルの数を表示するかどうか</param>
	public AnnotationImportOptionViewModel(AnnotationTag? tag, IReadOnlyList<AnnotationImportFileViewModel> files, string title, string detail, bool showsFileCount) {
		ArgumentNullException.ThrowIfNull(files);
		this._tag = tag;
		this._files = files;
		this.Title = title;
		this.Detail = detail;
		this.FileCountText = showsFileCount ? files.Count.ToString("N0", CultureInfo.CurrentCulture) : string.Empty;
		this.IsSelected = new BindableReactiveProperty<bool?>(this.GetIsSelected()).AddTo(this.CompositeDisposable);
	}

	/// <summary>
	/// 評価かタグの表示を取得します。
	/// </summary>
	public string Title {
		get;
	}

	/// <summary>
	/// タグの上の階層など、見分けるための表示を取得します。
	/// </summary>
	public string Detail {
		get;
	}

	/// <summary>
	/// 付けられるファイルの数の表示を取得します。1 つのファイルだけを選んでいる場合は空です。
	/// </summary>
	public string FileCountText {
		get;
	}

	/// <summary>
	/// 新しく作るタグかどうかを取得します。
	/// </summary>
	public bool IsNewTag {
		get {
			return this._tag is { ExistingTag: null };
		}
	}

	/// <summary>
	/// 付けるかどうかを取得します。一部のファイルにだけ付ける場合は <c>null</c> です。
	/// </summary>
	public BindableReactiveProperty<bool?> IsSelected {
		get;
	}

	/// <summary>
	/// 読み上げで使う、一覧の項目の名前を返します。
	/// </summary>
	/// <returns>評価かタグの表示</returns>
	public override string ToString() {
		return this.Title;
	}

	/// <summary>
	/// 付けるかどうかを、付けられるファイルすべてに反映します。
	/// </summary>
	/// <param name="isSelected">付ける場合は <c>true</c></param>
	internal void Apply(bool isSelected) {
		foreach (var file in this._files) {
			if (this._tag is null) {
				file.SelectRate(isSelected);
			} else {
				file.SelectTag(this._tag, isSelected);
			}
		}
	}

	/// <summary>
	/// ファイルの状態に合わせて、<see cref="IsSelected"/> を更新します。
	/// </summary>
	internal void Refresh() {
		this.IsSelected.Value = this.GetIsSelected();
	}

	/// <summary>
	/// ファイルの状態から、付けるかどうかを求めます。
	/// </summary>
	/// <returns>付けるかどうか。一部のファイルにだけ付ける場合は <c>null</c></returns>
	private bool? GetIsSelected() {
		var selectedCount = this._files.Count(x => this._tag is null ? x.IsRateSelected : x.IsTagSelected(this._tag));
		return selectedCount == 0 ? false : selectedCount == this._files.Count ? true : null;
	}
}