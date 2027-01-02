using System.IO;
using MediaDeck.Common.Utilities;
using MediaDeck.MediaItemTypes.Base.Models;
using Microsoft.Extensions.Logging;

namespace MediaDeck.MediaItemTypes.FolderGroup.Models;

/// <summary>
/// フォルダグループのサムネイルの元になる、代表のアイテムのファイルです。
/// </summary>
/// <param name="SmallPath">代表のアイテムの小さいサムネイルのパス。ない場合は null。</param>
/// <param name="LargePath">代表のアイテムの大きいサムネイルのパス。ない場合は null。</param>
/// <param name="LargeSize">代表のアイテムの大きいサムネイルの長辺の上限サイズ。ない場合は null。</param>
/// <param name="ImagePath">代表のアイテムが画像の場合は、元の画像のパス。それ以外は null。クラウドにしかない画像は、ダウンロードしないよう使わない。</param>
public readonly record struct FolderGroupThumbnailSource(string? SmallPath, string? LargePath, int? LargeSize, string? ImagePath) {
	/// <summary>
	/// フォルダグループのサムネイルを用意します。
	/// 代表のアイテムのサムネイルが大小ともそろっている場合はコピーし、大きいサムネイルのコピー元がない場合は、大小とも元の画像から作ります。
	/// </summary>
	/// <remarks>
	/// 画像は大きいサムネイルを持たないため、コピー元がない。小さいサムネイルだけをコピーすると、コピーした JPEG のものと
	/// 新しく作る WebP のものが混ざることがあるため、大小をまとめて作る（大小のファイル名は、フォルダーを除いて同じにする決まりになっている）。
	/// </remarks>
	/// <param name="size">用意するサムネイルのサイズ。</param>
	/// <param name="logger">ロガー。</param>
	/// <returns>サムネイル。コピー元も元の画像もない場合は null。</returns>
	public ThumbnailGenerationResult? Create(ThumbnailGenerationSize size, ILogger logger) {
		if (size.Large is { } largeSize) {
			// 設定のサイズを変えたあとは、代表のアイテムの大きいサムネイルから、今のサイズのものを作る
			var original = File.Exists(this.LargePath) ? this.LargePath
				: this.ImagePath is { } imagePath && !CloudOnlyFileUtility.IsCloudOnly(imagePath) ? imagePath
				: null;
			try {
				if (this.LargeSize == largeSize && File.Exists(this.SmallPath) && File.Exists(this.LargePath)) {
					return new(File.ReadAllBytes(this.SmallPath), File.ReadAllBytes(this.LargePath));
				}
				if (File.Exists(original)) {
					return ThumbnailImageUtility.CreateThumbnailsFromFile(original, (uint)size.Small, (uint)largeSize);
				}
			} catch (Exception ex) {
				// 元の画像が壊れている場合なども、小さいサムネイルは用意する
				logger.LogError(ex, "Failed to prepare large folder group thumbnail from {OriginalPath}", original);
			}
		}
		return File.Exists(this.SmallPath) ? new(File.ReadAllBytes(this.SmallPath), null) : null;
	}
}