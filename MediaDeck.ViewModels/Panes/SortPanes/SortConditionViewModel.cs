using MediaDeck.Common.Base;
using MediaDeck.Composition.Interfaces;
using MediaDeck.Composition.Stores.State.Model.Objects;
using MediaDeck.Core.Models.CustomProperties;
using MediaDeck.Core.Models.Files.Sort;

namespace MediaDeck.ViewModels.Panes.SortPanes;

/// <summary>
/// ソート条件ViewModel
/// </summary>
public class SortConditionViewModel : ViewModelBase {
	private readonly IStringProvider _stringProvider;
	private readonly CustomPropertiesManager _customProperties;

	/// <summary>
	/// <see cref="SortConditionViewModel"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="model">ソート条件モデル。</param>
	/// <param name="stringProvider">多言語リソースプロバイダー。</param>
	/// <param name="customProperties">カスタムプロパティの設定。</param>
	public SortConditionViewModel(SortObject model, IStringProvider stringProvider, CustomPropertiesManager customProperties) {
		this.Model = model;
		this._stringProvider = stringProvider;
		this._customProperties = customProperties;
		this.DisplayName = this.Model.DisplayName
			.ToBindableReactiveProperty(this.Model.DisplayName.Value ?? string.Empty)
			.AddTo(this.CompositeDisposable);

		this.ItemCount = new BindableReactiveProperty<int>(0).AddTo(this.CompositeDisposable);
		this.SummaryText = new BindableReactiveProperty<string>(string.Empty).AddTo(this.CompositeDisposable);

		this.Model.SortItemObjects.ObserveChanged()
			.Subscribe(_ => {
				this.UpdateSummary();
			})
			.AddTo(this.CompositeDisposable);
		// カスタムプロパティの名前を変えたときに、要約の名前も合わせる
		customProperties.Definitions
			.Skip(1)
			.Subscribe(_ => this.UpdateSummary())
			.AddTo(this.CompositeDisposable);

		this.UpdateSummary();
	}

	/// <summary>
	/// モデルを取得します。
	/// </summary>
	public SortObject Model {
		get;
	}

	/// <summary>
	/// 表示名を取得します。
	/// </summary>
	public BindableReactiveProperty<string> DisplayName {
		get;
	}

	/// <summary>
	/// ソート項目数を取得します。
	/// </summary>
	public BindableReactiveProperty<int> ItemCount {
		get;
	}

	/// <summary>
	/// ソート条件の概要テキストを取得します。
	/// </summary>
	public BindableReactiveProperty<string> SummaryText {
		get;
	}

	/// <summary>
	/// ソート条件の名前を返します。一覧の項目としてスクリーンリーダーに読み上げられます。
	/// </summary>
	/// <returns>ソート条件の名前。</returns>
	public override string ToString() {
		return string.IsNullOrEmpty(this.DisplayName.Value) ? this._stringProvider.GetString("SortManager_Untitled") : this.DisplayName.Value;
	}

	private void UpdateSummary() {
		this.ItemCount.Value = this.Model.SortItemObjects.Count;
		this.SummaryText.Value = SortDisplayHelper.FormatSummary(this.Model.SortItemObjects, this._stringProvider, this._customProperties);
	}
}