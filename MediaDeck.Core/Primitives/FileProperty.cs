using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces.Files;

namespace MediaDeck.Core.Primitives;

/// <summary>
/// 詳細ペインに表示するプロパティ 1 項目。
/// </summary>
/// <param name="id">項目の ID（<see cref="MediaDeck.Composition.Constants.DisplayItemIds"/>）</param>
/// <param name="title">タイトル</param>
/// <param name="text">値（内訳で表示する項目は <see langword="null"/>）</param>
public class FileProperty(string id, string title, string? text) {
	/// <summary>
	/// 項目の ID（<see cref="MediaDeck.Composition.Constants.DisplayItemIds"/>）
	/// </summary>
	public string Id {
		get;
	} = id;

	/// <summary>
	/// タイトル
	/// </summary>
	public string Title {
		get;
	} = title;

	/// <summary>
	/// 値。複数選択時は合計や範囲などの要約（内訳で表示する項目は <see langword="null"/>）
	/// </summary>
	public string? Text {
		get;
	} = text;

	/// <summary>
	/// 値の下に小さく添える補足（補足が無い項目は <see langword="null"/>）
	/// </summary>
	public string? SubText {
		get;
		init;
	}

	/// <summary>
	/// 項目の説明。項目名のツールチップに表示する（説明が無い項目は <see langword="null"/>）
	/// </summary>
	public string? Description {
		get;
		init;
	}

	/// <summary>
	/// 値ごとの件数の内訳（内訳で表示しない項目は空）
	/// </summary>
	public IReadOnlyList<FilePropertyBreakdownItem> Breakdown {
		get;
		init;
	} = [];

	/// <summary>
	/// 値ごとの件数の内訳があるかどうか
	/// </summary>
	public bool HasBreakdown {
		get {
			return this.Breakdown.Count > 0;
		}
	}

	/// <summary>
	/// この項目の値で検索するための条件を生成する関数。検索できない項目では <see langword="null"/>。
	/// </summary>
	public Func<DetailDateSearchPrecision, IReadOnlyList<ISearchCondition>>? CreateSearchConditions {
		get;
		init;
	}

	/// <summary>
	/// この項目の値で検索できるかどうか。
	/// </summary>
	public bool CanSearch {
		get {
			return this.CreateSearchConditions is not null;
		}
	}
}