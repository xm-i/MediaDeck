using MediaDeck.Common.Base;
using MediaDeck.Common.Extensions;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces;
using MediaDeck.Composition.Stores.Config.Model;
using MediaDeck.Core.Primitives;

namespace MediaDeck.ViewModels.Preferences.Config;

[Inject(InjectServiceLifetime.Transient)]
public class SearchConfigPageViewModel : ViewModelBase, IConfigPageViewModel {
	/// <summary>
	/// 設定画面に並べる、日時検索粒度の選択肢の順序（広い範囲から狭い範囲へ）
	/// </summary>
	private static readonly DetailDateSearchPrecision[] PrecisionDisplayOrder = [
		DetailDateSearchPrecision.Year,
		DetailDateSearchPrecision.Month,
		DetailDateSearchPrecision.Day,
		DetailDateSearchPrecision.Hour,
		DetailDateSearchPrecision.Minute,
		DetailDateSearchPrecision.Second,
	];
	/// <summary>
	/// ページ名
	/// </summary>
	public string PageName {
		get;
	}

	/// <summary>
	/// ページのアイコン（Segoe Fluent Icons のグリフ文字）
	/// </summary>
	public string PageIconGlyph {
		get;
	} = "\uE71E";

	/// <summary>
	/// ページの説明
	/// </summary>
	public string PageDescription {
		get;
	}


	public SearchConfigPageViewModel(SearchConfigModel searchConfig, IStringProvider stringProvider) {
		this.PageName = stringProvider.GetString("Config_Search_Name");
		this.PageDescription = stringProvider.GetString("Config_Search_Description");

		this.InitialLoadCount = searchConfig.InitialLoadCount.ToTwoWayBindableReactiveProperty(searchConfig.InitialLoadCount.Value, this.CompositeDisposable).AddTo(this.CompositeDisposable);
		this.IncrementalLoadCount = searchConfig.IncrementalLoadCount.ToTwoWayBindableReactiveProperty(searchConfig.IncrementalLoadCount.Value, this.CompositeDisposable).AddTo(this.CompositeDisposable);
		this.MaxLoadCount = searchConfig.MaxLoadCount.ToTwoWayBindableReactiveProperty(searchConfig.MaxLoadCount.Value, this.CompositeDisposable).AddTo(this.CompositeDisposable);

		this.DetailDateSearchPrecisionOptions = PrecisionDisplayOrder
			.Select(x => new DisplayObject<DetailDateSearchPrecision>(stringProvider.GetString($"Config_Search_DetailDateSearchPrecision_{x}"), x))
			.ToArray();
		this.SelectedDetailDateSearchPrecision = new BindableReactiveProperty<DisplayObject<DetailDateSearchPrecision>?>(
				this.DetailDateSearchPrecisionOptions.FirstOrDefault(x => x.Value == searchConfig.DetailDateSearchPrecision.Value)
				?? this.DetailDateSearchPrecisionOptions.First(x => x.Value == DetailDateSearchPrecision.Day))
			.AddTo(this.CompositeDisposable);
		// 画面を開いただけでは保存値を書き換えず、利用者が選んだときだけ反映する。選択が外れた null も無視する
		this.SelectedDetailDateSearchPrecision
			.Skip(1)
			.Subscribe(option => searchConfig.DetailDateSearchPrecision.Value = option?.Value ?? searchConfig.DetailDateSearchPrecision.Value)
			.AddTo(this.CompositeDisposable);
	}

	/// <summary>
	/// 初期ロード件数
	/// </summary>
	public BindableReactiveProperty<int> InitialLoadCount {
		get;
	}

	/// <summary>
	/// 増分読み込み件数
	/// </summary>
	public BindableReactiveProperty<int> IncrementalLoadCount {
		get;
	}

	/// <summary>
	/// 最大件数
	/// </summary>
	public BindableReactiveProperty<int> MaxLoadCount {
		get;
	}

	/// <summary>
	/// 詳細ペインの日時項目から検索するときの粒度の選択肢
	/// </summary>
	public IReadOnlyList<DisplayObject<DetailDateSearchPrecision>> DetailDateSearchPrecisionOptions {
		get;
	}

	/// <summary>
	/// 選択中の、詳細ペインの日時項目から検索するときの粒度
	/// </summary>
	public BindableReactiveProperty<DisplayObject<DetailDateSearchPrecision>?> SelectedDetailDateSearchPrecision {
		get;
	}
}