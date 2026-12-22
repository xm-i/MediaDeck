using System.Linq.Expressions;

using MediaDeck.Common.Utilities;
using MediaDeck.Composition.Tables;

namespace MediaDeck.Core.Models.Repositories.Objects;

public class FolderRepositoryConditionObject : RepositoryConditionObject {
	public required string DirectoryPath {
		get;
		init;
	}

	public required bool IncludeSubDirectories {
		get;
		init;
	}

	public override Expression<Func<MediaItem, bool>> WherePredicate() {
		if (this.DirectoryPath == null) {
			throw new InvalidOperationException();
		}
		var directoryPath = FolderPathUtility.NormalizeDriveRoot(this.DirectoryPath);
		if (this.IncludeSubDirectories) {
			var descendantPrefix = FolderPathUtility.GetDescendantPrefix(directoryPath);
			return MediaItem =>
				MediaItem.DirectoryPath == directoryPath || MediaItem.DirectoryPath.StartsWith(descendantPrefix);
		} else {
			return MediaItem =>
				MediaItem.DirectoryPath == directoryPath;
		}
	}
}