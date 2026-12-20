using System.Linq.Expressions;
using GenJsonConfig.Attributes;
using MediaDeck.Common.Utilities;
using MediaDeck.Composition.Interfaces.Files;
using MediaDeck.Composition.Interfaces.Notifications;
using MediaDeck.Composition.Tables;

namespace MediaDeck.Core.Models.Files.SearchConditions;

[GenerateJsonConfigDto]
[JsonConfigDerivedType("album")]
[Inject(InjectServiceLifetime.Transient)]
[Inject(InjectServiceLifetime.Transient, typeof(IRepositorySearchCondition))]
public class AlbumSearchCondition : ISearchCondition, IRepositorySearchCondition {
	public string AlbumPath {
		get {
			return field ?? throw new InvalidOperationException($"{nameof(this.AlbumPath)} is not initialized.");
		}
		set {
			field = value;
		}
	}

	public bool IncludeSubAlbums {
		get;
		set;
	}

	public string DisplayText {
		get {
			return $"Album={this.AlbumPath}{(this.IncludeSubAlbums ? "&IncludeSubAlbums" : "")}";
		}
	}

	public Expression<Func<MediaItem, bool>>? WherePredicate {
		get {
			if (this.IncludeSubAlbums) {
				var prefix = $"{this.AlbumPath}/";
				return MediaItem =>
					MediaItem.MediaItemAlbums.Any(mia =>
						mia.Album.Path == this.AlbumPath || mia.Album.Path.StartsWith(prefix));
			} else {
				return MediaItem =>
					MediaItem.MediaItemAlbums.Any(mia => mia.Album.Path == this.AlbumPath);
			}
		}
	}

	public bool IsMatchForSuggest(string searchWord) {
		return SearchTextNormalizer.Contains(this.AlbumPath, searchWord);
	}

	/// <summary>
	/// この条件のアルバムパスが、指定したアルバムそのものまたはその配下を指しているかを判定します。
	/// </summary>
	/// <param name="albumPath">判定の基準となるアルバムパス。</param>
	/// <returns>一致または配下の場合は <c>true</c>。</returns>
	public bool IsSelfOrDescendantOf(string albumPath) {
		return string.Equals(this.AlbumPath, albumPath, StringComparison.OrdinalIgnoreCase)
			|| this.AlbumPath.StartsWith($"{albumPath}/", StringComparison.OrdinalIgnoreCase);
	}

	/// <summary>
	/// アルバムのリネーム・削除を検索条件リストに反映します。
	/// 変更されたアルバム（とその配下）を指す条件は、リネームなら新しいパスの条件に置き換え、削除なら取り除きます。
	/// </summary>
	/// <param name="conditions">更新する検索条件リスト。</param>
	/// <param name="oldPath">変更前のアルバムパス。</param>
	/// <param name="newPath">変更後のアルバムパス。削除の場合は <c>null</c>。</param>
	/// <returns>リストを変更した場合は <c>true</c>。</returns>
	public static bool ApplyAlbumPathChange(IList<ISearchCondition> conditions, string oldPath, string? newPath) {
		var changed = false;
		for (var i = conditions.Count - 1; i >= 0; i--) {
			if (conditions[i] is not AlbumSearchCondition condition || !condition.IsSelfOrDescendantOf(oldPath)) {
				continue;
			}
			changed = true;
			if (newPath == null) {
				conditions.RemoveAt(i);
				continue;
			}
			conditions[i] = new AlbumSearchCondition {
				AlbumPath = $"{newPath}{condition.AlbumPath[oldPath.Length..]}",
				IncludeSubAlbums = condition.IncludeSubAlbums,
			};
		}
		return changed;
	}
}