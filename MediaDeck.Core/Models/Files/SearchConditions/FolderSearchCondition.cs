using System.Linq.Expressions;
using GenJsonConfig.Attributes;
using MediaDeck.Common.Utilities;
using MediaDeck.Composition.Interfaces.Files;
using MediaDeck.Composition.Interfaces.Notifications;
using MediaDeck.Composition.Tables;

namespace MediaDeck.Core.Models.Files.SearchConditions;

[GenerateJsonConfigDto]
[JsonConfigDerivedType("folder")]
[Inject(InjectServiceLifetime.Transient)]
[Inject(InjectServiceLifetime.Transient, typeof(IFolderSearchCondition))]
[Inject(InjectServiceLifetime.Transient, typeof(IRepositorySearchCondition))]
public class FolderSearchCondition : ISearchCondition, IFolderSearchCondition, IRepositorySearchCondition {
	public string FolderPath {
		get {
			return field ?? throw new InvalidOperationException($"{nameof(this.FolderPath)} is not initialized.");
		}
		set {
			field = value;
		}
	}

	public bool IncludeSubDirectories {
		get;
		set;
	}

	public string DisplayText {
		get {
			return $"Folder={this.FolderPath}{(this.IncludeSubDirectories ? "&IncludeSubFolders" : "")}";
		}
	}

	public Expression<Func<MediaItem, bool>>? WherePredicate {
		get {
			var folderPath = FolderPathUtility.NormalizeDriveRoot(this.FolderPath);
			if (this.IncludeSubDirectories) {
				var descendantPrefix = FolderPathUtility.GetDescendantPrefix(folderPath);
				return MediaItem =>
					MediaItem.DirectoryPath == folderPath || MediaItem.DirectoryPath.StartsWith(descendantPrefix);
			} else {
				return MediaItem =>
					MediaItem.DirectoryPath == folderPath;
			}
		}
	}

	public bool IsMatchForSuggest(string searchWord) {
		return SearchTextNormalizer.Contains(this.FolderPath, searchWord);
	}
}