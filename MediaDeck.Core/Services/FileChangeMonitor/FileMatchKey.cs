using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Tables;

namespace MediaDeck.Core.Services.FileChangeMonitor;

/// <summary>
/// 移動の前後で同じファイルかどうかを照合するための情報です。
/// </summary>
/// <param name="FilePath">ファイルのパス</param>
/// <param name="FileSize">ファイルサイズ</param>
/// <param name="Hash">ハッシュ値。計算していない場合は <c>null</c> か空</param>
/// <param name="ModifiedTime">更新日時。分からない場合は <c>null</c></param>
/// <param name="IsMatchedWithoutHash">中身を読んでいないためにハッシュ値がなく、名前・サイズ・更新日時で照合するファイルかどうか</param>
internal readonly record struct FileMatchKey(string FilePath, long FileSize, string? Hash, DateTime? ModifiedTime, bool IsMatchedWithoutHash) {
	/// <summary>
	/// DB レコードから照合用の情報を作ります。
	/// </summary>
	/// <param name="item">DB レコード</param>
	/// <returns>照合用の情報</returns>
	public static FileMatchKey FromMediaItem(MediaItem item) {
		return new(item.FilePath, item.FileSize, item.PreHash, item.ModifiedTime, item.HealthStatus == FileHealthStatus.NotRead);
	}

	/// <summary>
	/// ファイル名が同じかどうかを判定します。
	/// </summary>
	/// <param name="otherPath">もう一方のファイルのパス</param>
	/// <returns>大文字と小文字の違いを除いて同じ場合は <c>true</c></returns>
	public bool HasSameFileName(string otherPath) {
		return string.Equals(Path.GetFileName(this.FilePath), Path.GetFileName(otherPath), StringComparison.OrdinalIgnoreCase);
	}

	/// <summary>
	/// 移動の前後で同じファイルとみなせるかを判定します。
	/// </summary>
	/// <remarks>
	/// PreHash は先頭 1MB だけのハッシュで、後ろの内容だけが違うファイルでも一致するため、サイズの一致も条件にします。
	/// クラウドにしかないファイルは、ハッシュを計算するとダウンロードが始まるため、名前・サイズ・更新日時がすべて同じ場合に、同じファイルとみなします。
	/// 0 バイトのファイルは中身で見分けられないため、同じファイルとはみなしません。
	/// </remarks>
	/// <param name="other">もう一方のファイル</param>
	/// <returns>同じファイルとみなせる場合は <c>true</c></returns>
	public bool IsSameFile(FileMatchKey other) {
		if (this.FileSize <= 0 || this.FileSize != other.FileSize) {
			return false;
		}
		if (!string.IsNullOrEmpty(this.Hash) && !string.IsNullOrEmpty(other.Hash)) {
			return string.Equals(this.Hash, other.Hash, StringComparison.OrdinalIgnoreCase);
		}
		return (this.IsMatchedWithoutHash || other.IsMatchedWithoutHash)
			&& this.ModifiedTime is not null
			&& this.ModifiedTime == other.ModifiedTime
			&& this.HasSameFileName(other.FilePath);
	}
}