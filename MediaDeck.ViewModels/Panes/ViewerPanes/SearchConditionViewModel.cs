using System.Globalization;

using MediaDeck.Common.Base;
using MediaDeck.Composition.Interfaces;
using MediaDeck.Composition.Interfaces.Files;
using MediaDeck.Core.Models.Files.SearchConditions;

namespace MediaDeck.ViewModels.Panes.ViewerPanes;

/// <summary>
/// 検索条件および検索候補の ViewModel クラス。
/// </summary>
public class SearchConditionViewModel : ViewModelBase {
	private readonly IStringProvider _stringProvider;

	/// <summary>
	/// <see cref="SearchConditionViewModel"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="searchCondition">検索条件モデル。</param>
	/// <param name="stringProvider">多言語リソースプロバイダー。</param>
	/// <param name="isRecent">最近使った条件として検索候補に出すかどうか。</param>
	public SearchConditionViewModel(ISearchCondition searchCondition, IStringProvider stringProvider, bool isRecent = false) {
		this.SearchCondition = searchCondition;
		this.IsRecent = isRecent;
		this.CountText = new BindableReactiveProperty<string>(string.Empty).AddTo(this.CompositeDisposable);
		this._stringProvider = stringProvider;
		var display = SearchConditionDisplayHelper.Format(searchCondition, stringProvider);
		this.KindName = new BindableReactiveProperty<string>(display.KindName).AddTo(this.CompositeDisposable);
		this.IncludesChildren = display.IncludesChildren;
		this.Value = new BindableReactiveProperty<string>(display.Value).AddTo(this.CompositeDisposable);
		this.IsExcluded = searchCondition is IExcludableSearchCondition { IsExcluded: true };
		this.CanToggleExcluded = searchCondition is IExcludableSearchCondition;
		this.ToggleExcludedText = stringProvider.GetString(this.IsExcluded ? "SearchToken_Include" : "SearchToken_Exclude");
		this.ToolTip = new BindableReactiveProperty<string>(this.DecorateToolTip(display.ToolTip)).AddTo(this.CompositeDisposable);
		this.Detail = new BindableReactiveProperty<string>(display.Detail).AddTo(this.CompositeDisposable);
		this.HasDetail = new BindableReactiveProperty<bool>(!string.IsNullOrEmpty(display.Detail)).AddTo(this.CompositeDisposable);
	}

	/// <summary>
	/// トークンの前に薄く表示する種類名を取得します（例: 「タグ」「フォルダ」、プロパティならプロパティ名）。
	/// </summary>
	public BindableReactiveProperty<string> KindName {
		get;
	}

	/// <summary>
	/// 種類名の後に表示する値を取得します（例: フォルダ名だけ、「≥ 3」など）。
	/// </summary>
	public BindableReactiveProperty<string> Value {
		get;
	}

	/// <summary>
	/// 省略せずに全体を示すツールチップの文言を取得します（例: フォルダのフルパス）。
	/// </summary>
	public BindableReactiveProperty<string> ToolTip {
		get;
	}

	/// <summary>
	/// サジェストの 2 行目に表示する補足（親フォルダ、タグの一致理由など）を取得します。無ければ空文字列。
	/// </summary>
	public BindableReactiveProperty<string> Detail {
		get;
	}

	/// <summary>
	/// 補足表示（<see cref="Detail"/>）が空でないかどうかを取得します。
	/// </summary>
	public BindableReactiveProperty<bool> HasDetail {
		get;
	}

	/// <summary>
	/// サジェストの右端に表示するファイル数を取得します。無ければ空文字列。
	/// </summary>
	public BindableReactiveProperty<string> CountText {
		get;
	}

	/// <summary>
	/// 最近使った条件として出している検索候補かどうかを取得します。
	/// </summary>
	public bool IsRecent {
		get;
	}

	/// <summary>
	/// サブフォルダ・サブアルバムなど配下も対象に含む条件かどうかを取得します。
	/// </summary>
	public bool IncludesChildren {
		get;
	}

	/// <summary>
	/// 一致するものを除外する条件かどうかを取得します。
	/// </summary>
	public bool IsExcluded {
		get;
	}

	/// <summary>
	/// 除外に切り替えられる条件かどうかを取得します（フォルダ・アルバムなどは切り替えられない）。
	/// </summary>
	public bool CanToggleExcluded {
		get;
	}

	/// <summary>
	/// 除外を切り替えるメニューの文言を取得します（「除外する」または「除外をやめる」）。
	/// </summary>
	public string ToggleExcludedText {
		get;
	}

	/// <summary>
	/// 検索条件モデルを取得します。
	/// </summary>
	public ISearchCondition SearchCondition {
		get;
	}

	/// <summary>
	/// モデルの現在状態に基づいて表示文言を最新化します。
	/// </summary>
	public void RefreshDisplayText() {
		var display = SearchConditionDisplayHelper.Format(this.SearchCondition, this._stringProvider);
		SetIfChanged(this.KindName, display.KindName);
		SetIfChanged(this.Value, display.Value);
		SetIfChanged(this.ToolTip, this.DecorateToolTip(display.ToolTip));
		SetIfChanged(this.Detail, display.Detail);
		SetIfChanged(this.HasDetail, !string.IsNullOrEmpty(display.Detail));
	}

	/// <summary>
	/// サジェストの右端に表示するファイル数を更新します。
	/// </summary>
	/// <param name="count">ファイル数。数のない種類では <see langword="null"/>。</param>
	public void UpdateCount(long? count) {
		SetIfChanged(this.CountText, count?.ToString("N0", CultureInfo.CurrentCulture) ?? string.Empty);
	}

	/// <summary>
	/// 除外の条件では、ツールチップの先頭に除外であることを付けます。
	/// </summary>
	/// <param name="toolTip">元のツールチップ。</param>
	/// <returns>表示するツールチップ。</returns>
	private string DecorateToolTip(string toolTip) {
		return this.IsExcluded ? this._stringProvider.GetString("SearchToken_ExcludedFormat", toolTip) : toolTip;
	}

	/// <summary>
	/// 値が変わったときだけプロパティを更新します。
	/// </summary>
	/// <param name="property">更新対象のプロパティ。</param>
	/// <param name="value">新しい値。</param>
	private static void SetIfChanged<T>(BindableReactiveProperty<T> property, T value) {
		if (!EqualityComparer<T>.Default.Equals(property.Value, value)) {
			property.Value = value;
		}
	}

	/// <summary>
	/// 省略しない条件の内容を返します。一覧の項目としてスクリーンリーダーに読み上げられます。
	/// </summary>
	/// <returns>省略しない条件の内容。</returns>
	public override string ToString() {
		return this.ToolTip.Value;
	}
}