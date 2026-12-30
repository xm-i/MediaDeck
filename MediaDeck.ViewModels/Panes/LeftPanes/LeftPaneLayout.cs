namespace MediaDeck.ViewModels.Panes.LeftPanes;

/// <summary>
/// 左ペインに今出しているもの。左ペインを隠しているときは、どれも <c>false</c> です。
/// </summary>
/// <param name="IsRepositoryOpen">上の段（フォルダ・アルバム・タグ・履歴のどれか 1 つ）を出しているかどうか。</param>
/// <param name="IsSortOpen">下の段に、並べ替えを出しているかどうか。</param>
/// <param name="IsGroupOpen">下の段に、グループを出しているかどうか。</param>
/// <param name="IsFilterOpen">下の段に、フィルターを出しているかどうか。</param>
public sealed record LeftPaneLayout(bool IsRepositoryOpen, bool IsSortOpen, bool IsGroupOpen, bool IsFilterOpen) {
	/// <summary>
	/// 下の段に出しているものがあるかどうかを取得します。
	/// </summary>
	public bool HasConditions {
		get {
			return this.IsSortOpen || this.IsGroupOpen || this.IsFilterOpen;
		}
	}

	/// <summary>
	/// 左ペインを表示しているかどうかを取得します。
	/// </summary>
	public bool IsOpen {
		get {
			return this.IsRepositoryOpen || this.HasConditions;
		}
	}

	/// <summary>
	/// 上下の段の境目を動かせるようにするかどうかを取得します。
	/// 並べ替えとグループだけのときは、下の段の高さが中身で決まるため、境目を動かす必要がありません。
	/// </summary>
	public bool IsSplit {
		get {
			return this.IsRepositoryOpen && this.IsFilterOpen;
		}
	}

	/// <summary>
	/// 検索欄のそばのツールバーに、並べ替え・グループ・フィルターのどれかを出すかどうかを取得します。
	/// </summary>
	public bool HasToolbarItems {
		get {
			return !(this.IsSortOpen && this.IsGroupOpen && this.IsFilterOpen);
		}
	}
}