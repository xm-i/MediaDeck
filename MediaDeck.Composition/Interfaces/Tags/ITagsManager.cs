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
	/// タグの内容や所属カテゴリーが更新されたことを通知するストリーム
	/// </summary>
	public Observable<ITagModel> TagChanged {
		get;
	}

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
	/// タグをシステムから完全に削除する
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
	/// ファイルからタグを削除する
	/// </summary>
	/// <param name="fileModels">対象ファイル</param>
	/// <param name="tagId">削除するタグのID</param>
	/// <returns>タスク</returns>
	public Task RemoveTagAsync(IMediaItemModel[] fileModels, int tagId);

	/// <summary>
	/// データを初期化（ロード）する
	/// </summary>
	/// <returns>タスク</returns>
	public Task InitializeAsync();
}