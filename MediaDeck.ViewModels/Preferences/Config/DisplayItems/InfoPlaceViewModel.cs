using MediaDeck.Composition.Interfaces;
using MediaDeck.Composition.Stores.Config.Model;
using MediaDeck.Composition.Stores.Config.Model.Objects;
using MediaDeck.Core.Models.CustomProperties;
using MediaDeck.Core.Models.DisplayItems;

namespace MediaDeck.ViewModels.Preferences.Config.DisplayItems;

/// <summary>
/// サムネイルの下に表示する項目の設定の ViewModel。
/// </summary>
/// <remarks>
/// カードの行は、項目ごとの「上と同じ行」で表す。オンの項目は、すぐ上の項目と同じ行の右側に並ぶ。
/// </remarks>
public class InfoPlaceViewModel : DisplayItemPlaceViewModel {
	private readonly DisplayItemsConfigModel _config;

	/// <summary>
	/// <see cref="InfoPlaceViewModel"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="config">表示する項目の設定モデル</param>
	/// <param name="stringProvider">文字列プロバイダー</param>
	/// <param name="customProperties">カスタムプロパティの設定</param>
	public InfoPlaceViewModel(DisplayItemsConfigModel config, IStringProvider stringProvider, CustomPropertiesManager customProperties) : base(
		stringProvider.GetString("DisplayItems_Info_Name"),
		stringProvider.GetString("DisplayItems_Info_Hint"),
		stringProvider.GetString("DisplayItems_Info_Note"),
		DisplayItemCatalog.InfoItems,
		allowsCustomProperties: true,
		stringProvider,
		customProperties) {
		this._config = config;
		this.Load();
	}

	/// <inheritdoc />
	protected override bool IsCustomized {
		get {
			return this._config.InfoRows.Value is not null;
		}
	}

	/// <inheritdoc />
	protected override IEnumerable<DisplayItemRowViewModel> CreateRows() {
		return DisplayItemCatalog.ResolveInfoRows(this._config.InfoRows.Value)
			.SelectMany(x => x.Index())
			.Select(x => this.CreateRow(x.Item, joinsPrevious: x.Index > 0));
	}

	/// <inheritdoc />
	protected override DisplayItemRowViewModel CreateAddedRow(string itemId) {
		return this.CreateRow(itemId, joinsPrevious: false);
	}

	/// <inheritdoc />
	protected override void Save(IReadOnlyList<DisplayItemRowViewModel> rows) {
		var lines = new List<List<DisplayItemEntry>>();
		foreach (var row in rows) {
			if (row.JoinsPrevious.Value && lines is [.., var last]) {
				last.Add(new DisplayItemEntry(row.ItemId));
			} else {
				lines.Add([new DisplayItemEntry(row.ItemId)]);
			}
		}
		this._config.InfoRows.Value = [.. lines.Select(x => x.ToArray())];
	}

	/// <inheritdoc />
	protected override void ClearSettings() {
		this._config.InfoRows.Value = null;
	}

	/// <summary>
	/// 行を移動します。
	/// </summary>
	/// <remarks>
	/// 「上と同じ行」は項目に付いて動くが、そのままでは関係のない行の項目までつながりが変わるため、次のように補う。
	/// 同じ行の中で動かしたときは、行の区切りを変えない。行の先頭が抜けたら、次の項目が先頭を引き継ぐ。
	/// 行の途中に入ったら、その行に加わる。
	/// </remarks>
	/// <param name="rows">表示する項目の行</param>
	/// <param name="oldIndex">移動する行の位置</param>
	/// <param name="newIndex">移動先の位置</param>
	protected override void MoveCore(ObservableList<DisplayItemRowViewModel> rows, int oldIndex, int newIndex) {
		var (start, end) = GetLineRange(rows, oldIndex);
		var row = rows[oldIndex];
		if (newIndex >= start && newIndex <= end) {
			rows.Move(oldIndex, newIndex);
			for (var i = start; i <= end; i++) {
				rows[i].JoinsPrevious.Value = i > start;
			}
			return;
		}

		HandOverLineStart(rows, oldIndex);
		rows.Move(oldIndex, newIndex);
		if (newIndex + 1 < rows.Count && rows[newIndex + 1].JoinsPrevious.Value) {
			row.JoinsPrevious.Value = true;
		}
	}

	/// <inheritdoc />
	protected override void RemoveCore(ObservableList<DisplayItemRowViewModel> rows, int index) {
		HandOverLineStart(rows, index);
		base.RemoveCore(rows, index);
	}

	/// <inheritdoc />
	protected override void OnRowsUpdated(IReadOnlyList<DisplayItemRowViewModel> rows) {
		foreach (var (index, row) in rows.Index()) {
			row.CanJoinPrevious.Value = index > 0;
			if (index == 0) {
				row.JoinsPrevious.Value = false;
			}
		}
	}

	/// <summary>
	/// 項目を含むカードの行の、最初と最後の位置を取得します。
	/// </summary>
	/// <param name="rows">表示する項目の行</param>
	/// <param name="index">項目の位置</param>
	/// <returns>最初と最後の位置</returns>
	private static (int Start, int End) GetLineRange(ObservableList<DisplayItemRowViewModel> rows, int index) {
		var start = index;
		while (start > 0 && rows[start].JoinsPrevious.Value) {
			start--;
		}
		var end = index;
		while (end + 1 < rows.Count && rows[end + 1].JoinsPrevious.Value) {
			end++;
		}
		return (start, end);
	}

	/// <summary>
	/// カードの行の先頭の項目が抜けるときに、次の項目が先頭を引き継ぐようにします。
	/// </summary>
	/// <param name="rows">表示する項目の行</param>
	/// <param name="index">抜ける項目の位置</param>
	private static void HandOverLineStart(ObservableList<DisplayItemRowViewModel> rows, int index) {
		if (!rows[index].JoinsPrevious.Value && index + 1 < rows.Count) {
			rows[index + 1].JoinsPrevious.Value = false;
		}
	}

	/// <summary>
	/// 表示する項目の行を作ります。
	/// </summary>
	/// <param name="itemId">項目の ID</param>
	/// <param name="joinsPrevious">すぐ上の項目と同じ行に置くかどうか</param>
	/// <returns>表示する項目の行</returns>
	private DisplayItemRowViewModel CreateRow(string itemId, bool joinsPrevious) {
		var row = new DisplayItemRowViewModel(itemId, this.StringProvider, this.CustomProperties);
		row.JoinsPrevious.Value = joinsPrevious;
		row.JoinsPrevious
			.Skip(1)
			.Subscribe(_ => this.OnRowChanged())
			.AddTo(this.CompositeDisposable);
		return row;
	}
}