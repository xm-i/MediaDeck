using MediaDeck.Composition.Database;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Stores.State.Model.Objects;

namespace MediaDeck.Core.Models.Files.Sort;

/// <summary>
/// ソート項目の生成を行うファクトリクラス
/// </summary>
public static class SortItemFactory {
	/// <summary>
	/// 英字の大文字と小文字を区別しない SQLite の照合順序
	/// </summary>
	private const string NoCaseCollation = "NOCASE";

	/// <summary>
	/// ソート項目オブジェクトからソート項目インスタンスを生成します。
	/// </summary>
	/// <param name="sortItemObject">ソート項目オブジェクト</param>
	/// <param name="seed">ランダムソート用シード値（省略時は1）</param>
	/// <returns>生成されたソート項目インスタンス</returns>
	public static ISortItem Create(SortItemObject sortItemObject, int seed = 1) {
		return sortItemObject.SortItemKey switch {
			SortItemKey.FilePath => new SortItem(sortItemObject.SortItemKey, mf => (object?)mf.FilePath, sortItemObject.Direction),
			SortItemKey.CreationTime => new SortItem(sortItemObject.SortItemKey, mf => (object?)mf.CreationTime, sortItemObject.Direction),
			SortItemKey.ModifiedTime => new SortItem(sortItemObject.SortItemKey, mf => (object?)mf.ModifiedTime, sortItemObject.Direction),
			SortItemKey.LastAccessTime => new SortItem(sortItemObject.SortItemKey, mf => (object?)mf.LastAccessTime, sortItemObject.Direction),
			SortItemKey.RegisteredTime => new SortItem(sortItemObject.SortItemKey, mf => (object?)mf.RegisteredTime, sortItemObject.Direction),
			SortItemKey.FileSize => new SortItem(sortItemObject.SortItemKey, mf => (object?)mf.FileSize, sortItemObject.Direction),
			SortItemKey.Rate => new SortItem(sortItemObject.SortItemKey, mf => (object?)mf.Rate, sortItemObject.Direction),
			SortItemKey.Location => new SortItem(sortItemObject.SortItemKey, mf => (object?)mf.Latitude, sortItemObject.Direction, mf => mf.Latitude == null),
			SortItemKey.Resolution => new SortItem(sortItemObject.SortItemKey, mf => (object?)((long)mf.Width * mf.Height), sortItemObject.Direction),
			SortItemKey.UsageCount => new SortItem(sortItemObject.SortItemKey, mf => (object?)mf.UsageCount, sortItemObject.Direction),
			SortItemKey.Duration => new SortItem(sortItemObject.SortItemKey, mf => (object?)(mf.VideoFile != null ? mf.VideoFile.Duration : null), sortItemObject.Direction, mf => mf.VideoFile == null || mf.VideoFile.Duration == null),
			SortItemKey.TakenTime => new SortItem(sortItemObject.SortItemKey, mf => (object?)mf.TakenTime, sortItemObject.Direction, mf => mf.TakenTime == null),
			SortItemKey.LastViewedTime => new SortItem(sortItemObject.SortItemKey, mf => (object?)mf.LastViewedTime, sortItemObject.Direction, mf => mf.LastViewedTime == null),
			// 式の結果には列の照合順序が引き継がれないため、大文字と小文字を区別しない比較を明示する
			SortItemKey.FileName => new SortItem(
				sortItemObject.SortItemKey,
				mf => (object?)EF.Functions.Collate(mf.FilePath.Substring(mf.DirectoryPath.Length).TrimStart('\\', '/'), NoCaseCollation),
				sortItemObject.Direction),
			SortItemKey.Favorite => new SortItem(sortItemObject.SortItemKey, mf => (object?)mf.IsFavorite, sortItemObject.Direction),
			SortItemKey.MediaType => new SortItem(sortItemObject.SortItemKey, mf => (object?)mf.MediaType, sortItemObject.Direction),
			SortItemKey.Extension => new SortItem(
				sortItemObject.SortItemKey,
				mf => (object?)MediaDeckDbContext.GetFileExtension(mf.FilePath, mf.MediaType),
				sortItemObject.Direction,
				// 拡張子を取り出す関数を 2 回呼ぶと遅くなるため、拡張子があるかどうかは SQL だけで判定する
				mf => mf.MediaType == MediaType.FolderGroup || !mf.FilePath.Substring(mf.DirectoryPath.Length).Contains('.')),
			SortItemKey.Folder => new SortItem(sortItemObject.SortItemKey, mf => (object?)mf.DirectoryPath, sortItemObject.Direction),
			SortItemKey.Random => new RandomSortItem(seed, sortItemObject.SortItemKey, sortItemObject.Direction),
			_ => throw new ArgumentException($"Unsupported sort item key: {sortItemObject.SortItemKey}", nameof(sortItemObject)),
		};
	}
}