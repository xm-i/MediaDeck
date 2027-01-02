using MediaDeck.Common.Base;
using MediaDeck.Composition.Interfaces;
using MediaDeck.Composition.Interfaces.Files;
using MediaDeck.Core.Models.CustomProperties;
using MediaDeck.Core.Models.Files.Filter;

namespace MediaDeck.ViewModels.Panes.FilterPanes;

/// <summary>
/// フィルターの一覧に並べる、フィルター条件 1 件の ViewModel クラス。
/// </summary>
public class FilteringConditionViewModel : ViewModelBase {
	private readonly IStringProvider _stringProvider;
	private readonly CustomPropertiesManager _customProperties;

	/// <summary>
	/// <see cref="FilteringConditionViewModel"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="model">フィルター条件モデル。</param>
	/// <param name="isSelected">このフィルターを適用しているかどうか。</param>
	/// <param name="toggle">押したときに、適用と解除を切り替える処理。</param>
	/// <param name="stringProvider">多言語リソースプロバイダー。</param>
	/// <param name="customProperties">カスタムプロパティの設定。</param>
	public FilteringConditionViewModel(FilteringCondition model, Observable<bool> isSelected, Action toggle, IStringProvider stringProvider, CustomPropertiesManager customProperties) {
		this.Model = model;
		this._stringProvider = stringProvider;
		this._customProperties = customProperties;
		this.DisplayName = this.Model.DisplayName
			.Select(name => string.IsNullOrEmpty(name) ? stringProvider.GetString("FilterManager_Untitled") : name)
			.ToBindableReactiveProperty(string.Empty)
			.AddTo(this.CompositeDisposable);

		this.IsSelected = isSelected.ToBindableReactiveProperty().AddTo(this.CompositeDisposable);
		this.ToggleCommand = new ReactiveCommand().AddTo(this.CompositeDisposable);
		this.ToggleCommand.Subscribe(_ => toggle()).AddTo(this.CompositeDisposable);

		this.FilterItems = this.Model.FilterItemObjects
			.ToNotifyCollectionChanged(SynchronizationContextCollectionEventDispatcher.Current)
			.AddTo(this.CompositeDisposable);

		this.ItemCount = new BindableReactiveProperty<int>(0).AddTo(this.CompositeDisposable);
		this.SummaryText = new BindableReactiveProperty<string>(string.Empty).AddTo(this.CompositeDisposable);
		this.DetailTooltip = new BindableReactiveProperty<string>(string.Empty).AddTo(this.CompositeDisposable);

		this.Model.FilterItemObjects.ObserveChanged()
			.Subscribe(_ => {
				this.UpdateSummary();
			})
			.AddTo(this.CompositeDisposable);
		// カスタムプロパティの名前を変えたときに、概要の名前も合わせる
		customProperties.Definitions
			.Skip(1)
			.Subscribe(_ => this.UpdateSummary())
			.AddTo(this.CompositeDisposable);

		this.UpdateSummary();
	}

	/// <summary>
	/// モデルを取得します。
	/// </summary>
	public FilteringCondition Model {
		get;
	}

	/// <summary>
	/// 表示名を取得します。名前を付けていないフィルターでは、「名称未設定」の文言になります。
	/// </summary>
	public BindableReactiveProperty<string> DisplayName {
		get;
	}

	/// <summary>
	/// このフィルターを適用しているかどうかを取得します。
	/// </summary>
	public BindableReactiveProperty<bool> IsSelected {
		get;
	}

	/// <summary>
	/// このフィルターの適用と解除を切り替えるコマンドを取得します。
	/// </summary>
	public ReactiveCommand ToggleCommand {
		get;
	}

	/// <summary>
	/// フィルター項目コレクションを取得します。
	/// </summary>
	public INotifyCollectionChangedSynchronizedViewList<IFilterItemObject> FilterItems {
		get;
	}

	/// <summary>
	/// 登録されているフィルタールール件数を取得します。
	/// </summary>
	public BindableReactiveProperty<int> ItemCount {
		get;
	}

	/// <summary>
	/// フィルター条件の概要テキストを取得します。
	/// </summary>
	public BindableReactiveProperty<string> SummaryText {
		get;
	}

	/// <summary>
	/// ホバー表示用の詳細ツールチップテキストを取得します。
	/// </summary>
	public BindableReactiveProperty<string> DetailTooltip {
		get;
	}

	private void UpdateSummary() {
		IReadOnlyList<IFilterItemObject> items = [.. this.Model.FilterItemObjects];
		this.ItemCount.Value = items.Count;
		this.SummaryText.Value = FilterItemDisplayHelper.FormatSummary(items, this._stringProvider, this._customProperties);
		this.DetailTooltip.Value = FilterItemDisplayHelper.FormatDetailTooltip(items, this._stringProvider, this._customProperties);
	}

	/// <summary>
	/// フィルターの表示名を返します。一覧の項目としてスクリーンリーダーに読み上げられます。
	/// </summary>
	/// <returns>フィルターの表示名。</returns>
	public override string ToString() {
		return this.DisplayName.Value;
	}
}