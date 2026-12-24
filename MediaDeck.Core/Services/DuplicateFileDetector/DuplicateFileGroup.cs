using MediaDeck.Composition.Tables;

namespace MediaDeck.Core.Services.DuplicateFileDetector;

/// <summary>
/// 重複ファイルグループ
/// </summary>
public class DuplicateFileGroup {
	/// <summary>
	/// ハッシュ値
	/// </summary>
	public required string Hash {
		get;
		init;
	}

	/// <summary>
	/// 重複ファイルリスト
	/// </summary>
	public required List<MediaItem> Files {
		get;
		init;
	}

	/// <summary>
	/// 代表ファイル名（表示用）
	/// </summary>
	public string RepresentativeFileName {
		get {
			return this.Files.FirstOrDefault()?.FilePath ?? this.Hash;
		}
	}

	/// <summary>
	/// 代表ファイルのファイル名（表示用）。ファイルが無い場合はハッシュ値を返します。
	/// </summary>
	public string FileName {
		get {
			return Path.GetFileName(this.RepresentativeFileName);
		}
	}

	/// <summary>
	/// グループ内のファイル数
	/// </summary>
	public int FileCount {
		get {
			return this.Files.Count;
		}
	}

	/// <summary>
	/// 1 ファイルあたりのサイズ（バイト）。重複ファイルは同じ内容のため代表ファイルの値を使います。
	/// </summary>
	public long FileSize {
		get {
			return this.Files.FirstOrDefault()?.FileSize ?? 0;
		}
	}

	/// <summary>
	/// 1 ファイルだけ残した場合に空けられる容量（バイト）
	/// </summary>
	public long ReclaimableSize {
		get {
			return this.FileCount > 1 ? this.FileSize * (this.FileCount - 1) : 0;
		}
	}
}