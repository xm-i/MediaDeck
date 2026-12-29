using MediaDeck.Common.Utilities;
using MediaDeck.Composition.Interfaces.MediaItemTypes.Models;
using MediaDeck.Composition.Interfaces.Primitives;
using MediaDeck.Composition.Interfaces.Tags;
using MediaDeck.Composition.Objects;
using MediaDeck.Composition.Tables;
using R3;

namespace MediaDeck.Core.Tests.Models.Files.Sort;

/// <summary>
/// <see cref="IMediaItemModel"/> のテスト用スタブ実装
/// </summary>
public sealed class TestFileModel : MediaItem, IMediaItemModel {
	[global::System.Diagnostics.CodeAnalysis.SetsRequiredMembers]
	public TestFileModel() {
		this.DirectoryPath = string.Empty;
		this.FilePath = string.Empty;
		this.Description = string.Empty;
	}

	public Observable<Unit> Changed { get; } = Observable.Empty<Unit>();

	/// <summary>カスタムプロパティの値。</summary>
	public CustomPropertyValueSet? CustomPropertyValues {
		get;
		set;
	}

	/// <summary>サムネイルのみの変更通知。</summary>
	public Observable<Unit> ThumbnailChanged { get; } = Observable.Empty<Unit>();

	public long Id {
		get {
			return this.MediaItemId;
		}

		set {
			this.MediaItemId = value;
		}
	}
	public string? ThumbnailFilePath {
		get; set;
	}
	public new int ThumbnailSize {
		get {
			return base.ThumbnailSize;
		}

		set {
			base.ThumbnailSize = value;
		}
	}
	public string? LargeThumbnailFilePath {
		get; set;
	}
	/// <summary>サムネイルを作り直した回数。</summary>
	public int ThumbnailRevision {
		get; set;
	}
	public new int? LargeThumbnailSize {
		get {
			return base.LargeThumbnailSize;
		}

		set {
			base.LargeThumbnailSize = value;
		}
	}
	public bool Exists {
		get; set;
	}
	public ILocation? Location {
		get; set;
	}
	public List<ITagModel> Tags { get; set; } = new();
	public ComparableSize? Resolution {
		get; set;
	}
	public double? Duration {
		get; set;
	}
	public int? FileCount {
		get; set;
	}
	public double? ThumbnailTime {
		get; set;
	}
	public double? ResumeTime {
		get; set;
	}
	public int? ThumbnailPage {
		get; set;
	}
	public string? ThumbnailEntry {
		get; set;
	}
	public string? ThumbnailItemPath {
		get; set;
	}
	public new int Rate {
		get {
			return base.Rate;
		}

		set {
			base.Rate = value;
		}
	}
	public new int UsageCount {
		get {
			return base.UsageCount;
		}

		set {
			base.UsageCount = value;
		}
	}
	public new DateTime CreationTime {
		get {
			return base.CreationTime;
		}

		set {
			base.CreationTime = value;
		}
	}
	public new DateTime ModifiedTime {
		get {
			return base.ModifiedTime;
		}

		set {
			base.ModifiedTime = value;
		}
	}
	public new DateTime LastAccessTime {
		get {
			return base.LastAccessTime;
		}

		set {
			base.LastAccessTime = value;
		}
	}
	public new DateTime RegisteredTime {
		get {
			return base.RegisteredTime;
		}

		set {
			base.RegisteredTime = value;
		}
	}
	public new long FileSize {
		get {
			return base.FileSize;
		}

		set {
			base.FileSize = value;
		}
	}

	public Task IncrementUsageCountAsync() {
		return Task.CompletedTask;
	}

	public Task UpdateDescriptionAsync(string description) {
		return Task.CompletedTask;
	}

	public Task ExecuteFileAsync() {
		return Task.CompletedTask;
	}

	public Task ExecuteFileAsync(IExecutionProgramObjectModel program) {
		return Task.CompletedTask;
	}

	public Task ExecuteFileAsync(IExecutionProgramObjectModel program, StartPosition startPosition) {
		return Task.CompletedTask;
	}

	/// <summary>テスト用スタブのため何もしない。</summary>
	public void NotifyChanged() {
	}

	/// <summary>テスト用スタブのため何もしない。</summary>
	public void NotifyThumbnailChanged() {
	}

	/// <summary>テスト用スタブのため何もしない。</summary>
	public void Dispose() {
	}
}