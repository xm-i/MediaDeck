using MediaDeck.Composition.Interfaces.MediaItemTypes.Models;

namespace MediaDeck.Composition.Interfaces.Tags;

/// <summary>
/// タグ管理のインターフェース
/// </summary>
public interface ITagsManager {
	/// <summary>
	/// タグカテゴリーのリスト
	/// </summary>
	public IReadOnlyObservableList<ITagCategoryModel> TagCategories {
		get;
	}

	/// <summary>
	/// 未分類のタグカテゴリー（システム定義）
	/// </summary>
	public ITagCategoryModel NoCategory {
		get;
	}

	/// <summary>
	/// 全タグのリスト
	/// </summary>
	public IReadOnlyObservableList<ITagModel> Tags {
		get;
	}

	/// <summary>
	/// タグの使用回数が変わったことを通知するストリーム
	/// </summary>
	public Observable<Unit> UsageCountChanged {
		get;
	}

	/// <summary>
	/// タグの内容や所属カテゴリーが更新されたことを通知するストリーム
	/// </summary>
	public Observable<ITagModel> TagChanged {
		get;
	}

	/// <summary>
	/// タグカテゴリーの名前や詳細が更新されたことを通知するストリーム
	/// </summary>
	public Observable<ITagCategoryModel> TagCategoryChanged {
		get;
	}

	/// <summary>
	/// タグの親子関係が変わったことを通知するストリーム
	/// </summary>
	public Observable<Unit> TagHierarchyChanged {
		get;
	}

	/// <summary>
	/// タグが別のタグに統合されたことを通知するストリーム。
	/// データベースへの反映が終わったあと、消えるタグが <see cref="Tags"/> から取り除かれる前に通知する。
	/// 消えるタグを指しているものは、ここで統合先のタグに付け替える（取り除かれたあとの通知では、削除されたものとして扱われる）
	/// </summary>
	public Observable<TagMergedEvent> TagMerged {
		get;
	}

	/// <summary>
	/// 指定したタグ自身と、その子孫タグの ID を取得する
	/// </summary>
	/// <param name="tagId">起点のタグ ID</param>
	/// <returns>起点を先頭にした ID の一覧</returns>
	public IReadOnlyList<int> GetSelfAndDescendantTagIds(int tagId);

	/// <summary>
	/// 指定したタグの祖先タグを、近い順（親、祖父母…）に取得する
	/// </summary>
	/// <param name="tagModel">起点のタグ</param>
	/// <returns>祖先タグの一覧</returns>
	public IReadOnlyList<ITagModel> GetAncestorTags(ITagModel tagModel);

	/// <summary>
	/// <paramref name="parent"/> を <paramref name="tagModel"/> の親にできるかを検証する。自分自身や子孫を親にすると循環するためできない
	/// </summary>
	/// <param name="tagModel">親を変更するタグ</param>
	/// <param name="parent">新しい親タグ。親を外す場合は null</param>
	/// <returns>設定できる場合は true</returns>
	public bool CanSetParentTag(ITagModel tagModel, ITagModel? parent);

	/// <summary>
	/// タグの親を変更し、データベースに保存する。循環する場合は変更しない
	/// </summary>
	/// <param name="tagModel">親を変更するタグ</param>
	/// <param name="parent">新しい親タグ。親を外す場合は null</param>
	/// <returns>変更した場合は true</returns>
	public Task<bool> SetParentTagAsync(ITagModel tagModel, ITagModel? parent);

	/// <summary>
	/// 新規タグカテゴリーを即座に作成し、データベースに保存する
	/// </summary>
	/// <param name="name">カテゴリー名</param>
	/// <param name="detail">説明</param>
	/// <returns>作成されたタグカテゴリー</returns>
	public Task<ITagCategoryModel> CreateTagCategoryAsync(string name = "", string detail = "");

	/// <summary>
	/// タグカテゴリーを更新し、データベースに保存する
	/// </summary>
	/// <param name="categoryModel">更新対象のカテゴリーモデル</param>
	/// <param name="name">新しいカテゴリー名</param>
	/// <param name="detail">新しい説明</param>
	/// <returns>タスク</returns>
	public Task UpdateTagCategoryAsync(ITagCategoryModel categoryModel, string name, string detail);

	/// <summary>
	/// タグカテゴリをシステムから完全に削除する
	/// </summary>
	/// <param name="categoryModel">削除するタグカテゴリのモデル</param>
	/// <returns>タスク</returns>
	public Task DeleteTagCategoryAsync(ITagCategoryModel categoryModel);

	/// <summary>
	/// ID でタグを検索する。どのスレッドからも呼び出せる
	/// </summary>
	/// <param name="tagId">タグ ID</param>
	/// <returns>見つかったタグ。見つからない場合は null</returns>
	public ITagModel? FindTagById(int tagId);

	/// <summary>
	/// 名前でタグを検索する
	/// </summary>
	/// <param name="tagName">タグ名</param>
	/// <returns>見つかったタグ。見つからない場合は null</returns>
	public Task<ITagModel?> FindTagByNameAsync(string tagName);

	/// <summary>
	/// タグ名が使用できるかを検証する。前後の空白は無視し、<paramref name="self"/> 以外のタグと同じ名前（大文字と小文字は区別する）を重複とみなす。
	/// </summary>
	/// <param name="tagName">検証するタグ名</param>
	/// <param name="self">名前を変更しようとしているタグ。新規作成時は null</param>
	/// <returns>検証結果</returns>
	public TagNameValidationResult ValidateTagName(string? tagName, ITagModel? self = null);

	/// <summary>
	/// 既存のタグと重複しないタグ名を生成する。<paramref name="baseName"/> が使用済みの場合は「名前 (2)」のように番号を付ける
	/// </summary>
	/// <param name="baseName">元にする名前</param>
	/// <returns>重複しないタグ名</returns>
	public string CreateUniqueTagName(string baseName);

	/// <summary>
	/// タグを即座に作成し、データベースに保存する。
	/// タグ名は前後の空白を除いて保存し、空の場合は作成しない。同じ名前のタグが既にある場合は新規作成せずに既存のタグを返す
	/// </summary>
	/// <param name="tagCategoryId">カテゴリーID</param>
	/// <param name="tagName">タグ名</param>
	/// <param name="ruby">読み</param>
	/// <param name="detail">詳細</param>
	/// <param name="aliases">別名リスト</param>
	/// <returns>作成されたタグ、または同じ名前の既存タグ。タグ名が空の場合は null</returns>
	public Task<ITagModel?> CreateTagImmediatelyAsync(int? tagCategoryId, string tagName, string? ruby, string detail, IEnumerable<ITagAliasModel> aliases);

	/// <summary>
	/// タグの内容を更新し、データベースに保存する。
	/// タグ名が空、または他のタグと重複する場合は名前だけを変更せず、それ以外の項目を保存する
	/// </summary>
	/// <param name="tagModel">更新対象のタグモデル</param>
	/// <param name="targetCategory">所属先のカテゴリーモデル</param>
	/// <param name="tagName">タグ名</param>
	/// <param name="ruby">読み</param>
	/// <param name="detail">詳細</param>
	/// <param name="aliases">別名リスト</param>
	/// <returns>タグ名の検証結果。<see cref="TagNameValidationResult.Valid"/> 以外の場合、名前は変更されていない</returns>
	public Task<TagNameValidationResult> UpdateTagAsync(ITagModel tagModel, ITagCategoryModel targetCategory, string tagName, string? ruby, string detail, IEnumerable<ITagAliasModel> aliases);

	/// <summary>
	/// タグを統合すると何が変わるかを取得する。データベースは変更しない
	/// </summary>
	/// <param name="source">統合されて消えるタグ</param>
	/// <param name="target">統合先のタグ</param>
	/// <param name="cancellationToken">キャンセルトークン</param>
	/// <returns>統合で変わる内容。統合できない組み合わせの場合は null</returns>
	public Task<TagMergePreview?> CreateMergePreviewAsync(ITagModel source, ITagModel target, CancellationToken cancellationToken = default);

	/// <summary>
	/// <paramref name="source"/> を <paramref name="target"/> に統合する。
	/// ファイルに付いたタグと子タグを <paramref name="target"/> へ付け替え、名前・読み・エイリアスを <paramref name="target"/> のエイリアスに加えて、<paramref name="source"/> を削除する。
	/// 保存されている検索条件の中のタグも付け替える
	/// </summary>
	/// <param name="source">統合されて消えるタグ</param>
	/// <param name="target">統合先のタグ</param>
	/// <returns>統合した場合は true。同じタグや、すでに削除されたタグを指定した場合は false</returns>
	public Task<bool> MergeTagAsync(ITagModel source, ITagModel target);

	/// <summary>
	/// タグをシステムから完全に削除する。子タグは削除するタグの親へ付け替える
	/// </summary>
	/// <param name="tagModel">削除するタグのモデル</param>
	/// <returns>タスク</returns>
	public Task DeleteTagAsync(ITagModel tagModel);

	/// <summary>
	/// ファイルにタグを追加する
	/// </summary>
	/// <param name="fileModels">対象ファイル</param>
	/// <param name="tag">追加するタグ</param>
	/// <returns>タスク</returns>
	public Task AddTagAsync(IMediaItemModel[] fileModels, ITagModel tag);

	/// <summary>
	/// 複数のタグを、まとめてファイルに付けます。まだないタグは作ります。途中で失敗した場合は、何も変わりません。
	/// 読み込み済みのファイルのモデルは書き換えないため、呼び出し元で反映します。
	/// </summary>
	/// <param name="items">付けるタグ。新しく作る親タグも含める</param>
	/// <returns>ファイルの ID ごとの、新しく付いたタグ</returns>
	public Task<IReadOnlyDictionary<long, IReadOnlyList<ITagModel>>> ImportTagsAsync(IReadOnlyCollection<TagImportItem> items);

	/// <summary>
	/// ファイルからタグを削除する
	/// </summary>
	/// <param name="fileModels">対象ファイル</param>
	/// <param name="tagId">削除するタグのID</param>
	/// <returns>タスク</returns>
	public Task RemoveTagAsync(IMediaItemModel[] fileModels, int tagId);

	/// <summary>
	/// ファイルが DB から削除されてタグが外れた分だけ、タグの使用回数を減らす。UI スレッドで呼び出すこと
	/// </summary>
	/// <param name="removedCounts">タグIDごとの、外れた件数</param>
	public void SubtractUsageCounts(IReadOnlyDictionary<int, int> removedCounts);

	/// <summary>
	/// データを初期化（ロード）する
	/// </summary>
	/// <returns>タスク</returns>
	public Task InitializeAsync();
}