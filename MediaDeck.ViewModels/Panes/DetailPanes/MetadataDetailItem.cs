using MediaDeck.Common.Utilities;

namespace MediaDeck.ViewModels.Panes.DetailPanes;

/// <summary>
/// 詳細ペインのメタデータ一覧に表示する 1 項目。
/// </summary>
/// <param name="key">メタデータキー。</param>
/// <param name="value">メタデータ値。</param>
/// <param name="canSearch">この値で一致検索できるかどうか。</param>
public sealed class MetadataDetailItem(string key, string value, bool canSearch) {
	/// <summary>
	/// 一覧に表示する値の文字数の上限。超える値は省略し、全文はダイアログで表示する。
	/// </summary>
	public const int MaxPreviewLength = 100;

	/// <summary>
	/// 一覧に表示する値の行数の上限。短くても改行の多い値で、詳細ペインが縦に伸びないようにする。
	/// </summary>
	public const int MaxPreviewLines = 5;

	private readonly TextPreview _preview = TextPreview.Create(value, MaxPreviewLength, MaxPreviewLines);

	/// <summary>
	/// メタデータキー。
	/// </summary>
	public string Key {
		get;
	} = key;

	/// <summary>
	/// メタデータ値の全文。
	/// </summary>
	public string Value {
		get;
	} = value;

	/// <summary>
	/// この値で一致検索できるかどうか。
	/// </summary>
	public bool CanSearch {
		get;
	} = canSearch;

	/// <summary>
	/// 値をコピーできるかどうか。
	/// </summary>
	public bool CanCopy {
		get {
			return this.Value.Length > 0;
		}
	}

	/// <summary>
	/// 一覧に表示する値。長い値は、先頭だけにして省略する。
	/// </summary>
	public string PreviewText {
		get {
			return this._preview.Text;
		}
	}

	/// <summary>
	/// 一覧で値を省略しているかどうか。
	/// </summary>
	public bool IsTruncated {
		get {
			return this._preview.IsTruncated;
		}
	}
}