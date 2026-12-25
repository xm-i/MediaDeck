using MediaDeck.Common.Utilities;
using MediaDeck.Composition.Database;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces.Tags;
using MediaDeck.Core.Models.Tags;

namespace MediaDeck.WebViewer.Media;

/// <summary>
/// 検索欄に出すタグとフォルダーの候補と、フォルダーの一覧を探すリポジトリ
/// </summary>
/// <remarks>
/// タグはアプリ本体の検索欄と同じく、タグ名・ふりがな・ローマ字・別名で探します。
/// フォルダーはフォルダー名で探し、ファイルを直接含まない親フォルダーも候補にします。
/// </remarks>
[Inject(InjectServiceLifetime.Singleton)]
internal sealed class WebViewerSuggestionRepository {
	/// <summary>
	/// 種別ごとに返す候補の数の上限
	/// </summary>
	public const int MaxSuggestionsPerKind = 8;

	/// <summary>
	/// 探す文字列の長さの上限
	/// </summary>
	public const int MaxQueryLength = 100;

	/// <summary>
	/// フォルダーの一覧を読み込み直すまでの時間。入力のたびに集計しないよう、しばらく使い回す
	/// </summary>
	private static readonly TimeSpan FolderCacheDuration = TimeSpan.FromSeconds(30);

	private readonly IDbContextFactory<MediaDeckDbContext> _dbFactory;
	private readonly ITagsManager _tagsManager;
	private readonly TimeProvider _timeProvider;
	/// <summary>
	/// 前回読み込んだフォルダーの一覧。同時に読み込み直しても結果は同じため、排他はしない
	/// </summary>
	private volatile FolderCountCache? _folderCache;

	/// <summary>
	/// <see cref="WebViewerSuggestionRepository"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="dbFactory">DB コンテキストのファクトリー</param>
	/// <param name="tagsManager">タグマネージャー</param>
	public WebViewerSuggestionRepository(IDbContextFactory<MediaDeckDbContext> dbFactory, ITagsManager tagsManager)
		: this(dbFactory, tagsManager, TimeProvider.System) {
	}

	/// <summary>
	/// 時刻の取得元を指定して、<see cref="WebViewerSuggestionRepository"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="dbFactory">DB コンテキストのファクトリー</param>
	/// <param name="tagsManager">タグマネージャー</param>
	/// <param name="timeProvider">時刻の取得元</param>
	internal WebViewerSuggestionRepository(IDbContextFactory<MediaDeckDbContext> dbFactory, ITagsManager tagsManager, TimeProvider timeProvider) {
		this._dbFactory = dbFactory;
		this._tagsManager = tagsManager;
		this._timeProvider = timeProvider;
	}

	/// <summary>
	/// 入力した文字列に一致するタグとフォルダーの候補を取得します。
	/// </summary>
	/// <param name="query">入力した文字列</param>
	/// <param name="cancellationToken">キャンセルトークン</param>
	/// <returns>候補（タグ、フォルダーの順）。文字列が空か長すぎる場合は空</returns>
	public async Task<IReadOnlyList<WebViewerSuggestion>> SuggestAsync(string? query, CancellationToken cancellationToken) {
		var text = query?.Trim();
		if (string.IsNullOrEmpty(text) || text.Length > MaxQueryLength) {
			return [];
		}
		var folders = await this.GetFolderCountsAsync(cancellationToken).ConfigureAwait(false);
		return [.. this.SuggestTags(text), .. SuggestFolders(folders, text)];
	}

	/// <summary>
	/// 指定したフォルダーのすぐ下にあるフォルダーを、名前の順に取得します。
	/// </summary>
	/// <param name="parentPath">親フォルダーのパス。空の場合はいちばん上のフォルダーを返す</param>
	/// <param name="cancellationToken">キャンセルトークン</param>
	/// <returns>フォルダーの一覧</returns>
	public async Task<IReadOnlyList<WebViewerFolder>> GetChildFoldersAsync(string? parentPath, CancellationToken cancellationToken) {
		return SelectChildFolders(await this.GetFolderCountsAsync(cancellationToken).ConfigureAwait(false), parentPath);
	}

	/// <summary>
	/// フォルダーの一覧から、指定したフォルダーのすぐ下にあるものを選びます。
	/// </summary>
	/// <remarks>
	/// ファイルを直接含まず、サブフォルダーが 1 つしかないフォルダーは、開く手間を減らすためサブフォルダーとまとめて 1 つの項目にします。
	/// </remarks>
	/// <param name="folders">フォルダーとファイル数（サブフォルダーを含む）の一覧</param>
	/// <param name="parentPath">親フォルダーのパス。空の場合はいちばん上のフォルダーを返す</param>
	/// <returns>フォルダーの一覧（名前の順）</returns>
	internal static IReadOnlyList<WebViewerFolder> SelectChildFolders(IReadOnlyList<FolderCount> folders, string? parentPath) {
		var children = folders.ToLookup(x => Path.GetDirectoryName(x.Path) ?? string.Empty, StringComparer.Ordinal);
		var result = new List<WebViewerFolder>();
		foreach (var child in children[parentPath ?? string.Empty]) {
			var folder = child;
			while (children[folder.Path].Take(2).ToArray() is [var onlyChild] && onlyChild.Count == folder.Count) {
				folder = onlyChild;
			}
			var label = string.IsNullOrEmpty(parentPath) ? folder.Path : Path.GetRelativePath(parentPath, folder.Path);
			result.Add(new WebViewerFolder(folder.Path, label, folder.Count, children.Contains(folder.Path)));
		}
		return [.. result.OrderBy(x => x.Label, StringComparer.CurrentCultureIgnoreCase)];
	}

	/// <summary>
	/// 文字列に一致するタグの候補を、名前が文字列で始まるもの、使用数の多いものの順に返します。
	/// </summary>
	/// <param name="text">入力した文字列</param>
	/// <returns>タグの候補</returns>
	private IEnumerable<WebViewerSuggestion> SuggestTags(string text) {
		// アプリ本体の UI スレッドで変更される一覧のため、先に複製してから読む
		var matches = new List<(ITagModel Tag, string? Alias)>();
		foreach (var tag in this._tagsManager.Tags.ToArray()) {
			if (tag.MatchesFilter(text, out var alias)) {
				matches.Add((tag, alias));
			}
		}
		return matches
			.OrderByDescending(x => SearchTextNormalizer.StartsWith(x.Tag.TagName, text))
			.ThenByDescending(x => x.Tag.UsageCount.Value)
			.ThenBy(x => x.Tag.TagName, StringComparer.CurrentCultureIgnoreCase)
			.Take(MaxSuggestionsPerKind)
			.Select(x => new WebViewerSuggestion(
				WebViewerSuggestionKind.Tag,
				x.Tag.TagId.ToString(System.Globalization.CultureInfo.InvariantCulture),
				x.Tag.TagName,
				x.Alias,
				x.Tag.UsageCount.Value));
	}

	/// <summary>
	/// フォルダー名が文字列を含むフォルダーの候補を、名前が文字列で始まるもの、ファイル数の多いものの順に返します。
	/// </summary>
	/// <param name="folders">フォルダーとファイル数（サブフォルダーを含む）の一覧</param>
	/// <param name="text">入力した文字列</param>
	/// <returns>フォルダーの候補</returns>
	internal static IEnumerable<WebViewerSuggestion> SuggestFolders(IReadOnlyList<FolderCount> folders, string text) {
		return folders
			.Where(x => SearchTextNormalizer.Contains(x.Name, text))
			.OrderByDescending(x => SearchTextNormalizer.StartsWith(x.Name, text))
			.ThenByDescending(x => x.Count)
			.ThenBy(x => x.Path, StringComparer.CurrentCultureIgnoreCase)
			.Take(MaxSuggestionsPerKind)
			.Select(x => new WebViewerSuggestion(WebViewerSuggestionKind.Folder, x.Path, x.Name, x.Path, x.Count));
	}

	/// <summary>
	/// フォルダーとファイル数の一覧を取得します。しばらくの間は前回の結果を使い回します。
	/// </summary>
	/// <param name="cancellationToken">キャンセルトークン</param>
	/// <returns>フォルダーとファイル数の一覧</returns>
	private async Task<IReadOnlyList<FolderCount>> GetFolderCountsAsync(CancellationToken cancellationToken) {
		var now = this._timeProvider.GetUtcNow();
		if (this._folderCache is { } cache && now - cache.LoadedAt < FolderCacheDuration) {
			return cache.Folders;
		}
		await using var db = await this._dbFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
		var directories = await db.MediaItems
			.AsNoTracking()
			.Where(x => x.IsExists && x.MediaType != MediaType.FolderGroup)
			.GroupBy(x => x.DirectoryPath)
			.Select(x => new { Path = x.Key, Count = x.Count() })
			.ToListAsync(cancellationToken)
			.ConfigureAwait(false);
		var folders = AggregateFolders(directories.Select(x => (x.Path, x.Count)));
		this._folderCache = new(now, folders);
		return folders;
	}

	/// <summary>
	/// ファイルを直接含むフォルダーごとのファイル数から、親フォルダーも含めたフォルダーごとのファイル数（サブフォルダーを含む）を求めます。
	/// </summary>
	/// <param name="directories">フォルダーのパスと、そのフォルダーが直接含むファイル数</param>
	/// <returns>フォルダーとファイル数の一覧</returns>
	internal static IReadOnlyList<FolderCount> AggregateFolders(IEnumerable<(string Path, int Count)> directories) {
		var counts = new Dictionary<string, int>(StringComparer.Ordinal);
		foreach (var (path, count) in directories) {
			for (var current = path; !string.IsNullOrEmpty(current); current = Path.GetDirectoryName(current)) {
				counts[current] = counts.GetValueOrDefault(current) + count;
			}
		}
		return [.. counts.Select(x => new FolderCount(x.Key, GetFolderName(x.Key), x.Value))];
	}

	/// <summary>
	/// フォルダーのパスから表示名を求めます。ドライブのルートなど名前がない場合はパスをそのまま使います。
	/// </summary>
	/// <param name="path">フォルダーのパス</param>
	/// <returns>表示名</returns>
	private static string GetFolderName(string path) {
		var name = Path.GetFileName(Path.TrimEndingDirectorySeparator(path));
		return string.IsNullOrEmpty(name) ? path : name;
	}

	/// <summary>
	/// フォルダーとファイル数
	/// </summary>
	/// <param name="Path">フォルダーのパス</param>
	/// <param name="Name">フォルダー名</param>
	/// <param name="Count">ファイル数（サブフォルダーを含む）</param>
	internal sealed record FolderCount(string Path, string Name, int Count);

	/// <summary>
	/// 読み込んだフォルダーの一覧と、読み込んだ時刻
	/// </summary>
	/// <param name="LoadedAt">読み込んだ時刻</param>
	/// <param name="Folders">フォルダーとファイル数の一覧</param>
	private sealed record FolderCountCache(DateTimeOffset LoadedAt, IReadOnlyList<FolderCount> Folders);
}