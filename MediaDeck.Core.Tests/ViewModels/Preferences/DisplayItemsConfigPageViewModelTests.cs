using MediaDeck.Composition.Constants;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Stores.Config.Model;
using MediaDeck.Composition.Stores.Config.Model.Objects;
using MediaDeck.Core.Models.CustomProperties;
using MediaDeck.Core.Models.DisplayItems;
using MediaDeck.ViewModels.Preferences.Config;
using MediaDeck.ViewModels.Preferences.Config.DisplayItems;
using R3;
using Shouldly;

namespace MediaDeck.Core.Tests.ViewModels.Preferences;

/// <summary>
/// <see cref="DisplayItemsConfigPageViewModel"/> と、場所ごとの ViewModel の単体テスト。
/// </summary>
public sealed class DisplayItemsConfigPageViewModelTests : IDisposable {
	private readonly DisplayItemsConfigModel _config = new();
	private readonly CustomPropertiesManager _customProperties = TestCustomProperties.CreateManager();
	private readonly DisplayItemsConfigPageViewModel _sut;

	/// <summary>
	/// <see cref="DisplayItemsConfigPageViewModelTests"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	public DisplayItemsConfigPageViewModelTests() {
		this._sut = new DisplayItemsConfigPageViewModel(this._config, new StubStringProvider(), this._customProperties);
	}

	/// <summary>
	/// テスト対象を破棄します。
	/// </summary>
	public void Dispose() {
		this._sut.Dispose();
	}

	/// <summary>
	/// 詳細ペインの設定
	/// </summary>
	private DisplayItemPlaceViewModel DetailPane {
		get {
			return this._sut.Places[0];
		}
	}

	/// <summary>
	/// サムネイルの上の設定
	/// </summary>
	private DisplayItemPlaceViewModel Overlay {
		get {
			return this._sut.Places[1];
		}
	}

	/// <summary>
	/// サムネイルの下の設定
	/// </summary>
	private DisplayItemPlaceViewModel Info {
		get {
			return this._sut.Places[2];
		}
	}

	/// <summary>
	/// ツールチップの設定
	/// </summary>
	private DisplayItemPlaceViewModel ToolTip {
		get {
			return this._sut.Places[3];
		}
	}

	/// <summary>
	/// ステータスバーの設定
	/// </summary>
	private DisplayItemPlaceViewModel StatusBar {
		get {
			return this._sut.Places[4];
		}
	}

	/// <summary>
	/// 開いただけでは設定を変えず、初期状態の項目と、残りの追加できる項目を並べることを検証します。
	/// </summary>
	[Fact]
	public void Constructor_ShowsDefaultsWithoutChangingConfig() {
		this.DetailPane.Items.Select(x => x.ItemId).ShouldBe(DisplayItemCatalog.DefaultDetailPaneItems);
		this.DetailPane.AvailableItems.Select(x => x.ItemId).ShouldBe([DisplayItemIds.Duration, DisplayItemIds.FileCount]);
		this.Overlay.Items.Select(x => (x.ItemId, x.SelectedCorner.Value?.Value)).ShouldBe([
			(DisplayItemIds.MediaType, OverlayCorner.TopRight),
			(DisplayItemIds.Duration, OverlayCorner.BottomRight),
			(DisplayItemIds.FileCount, OverlayCorner.BottomRight),
		]);
		this.InfoText.ShouldBe("FileName+Favorite/DisplayTime+Resolution");
		this.ToolTip.Items.Select(x => x.ItemId).ShouldBe(DisplayItemCatalog.DefaultToolTipItems);
		this.ToolTip.AvailableItems.Count.ShouldBe(DisplayItemCatalog.ToolTipItems.Count - DisplayItemCatalog.DefaultToolTipItems.Count);
		this.StatusBar.Items.Select(x => x.ItemId).ShouldBe(DisplayItemCatalog.DefaultStatusBarItems);
		this.StatusBar.AvailableItems.Count.ShouldBe(DisplayItemCatalog.StatusBarItems.Count - DisplayItemCatalog.DefaultStatusBarItems.Count);

		foreach (var place in this._sut.Places) {
			place.CanReset.Value.ShouldBeFalse();
			place.ResetCommand.CanExecute().ShouldBeFalse();
			place.IsEmpty.Value.ShouldBeFalse();
			place.ToString().ShouldBe(place.Name);
			place.Items.ShouldAllBe(x => x.ToString() == x.Name);
			place.AvailableItems.ShouldAllBe(x => x.ToString() == x.Name);
		}
		this._config.DetailPaneItems.Value.ShouldBeNull();
		this._config.OverlayItems.Value.ShouldBeNull();
		this._config.InfoRows.Value.ShouldBeNull();
		this._config.ToolTipItems.Value.ShouldBeNull();
		this._config.StatusBarItems.Value.ShouldBeNull();
	}

	/// <summary>
	/// 選択が一時的に外れても、最後に選んだ場所を表示し続けることを検証します。
	/// </summary>
	[Fact]
	public void CurrentPlace_KeepsLastSelection() {
		this._sut.CurrentPlace.Value.ShouldBeSameAs(this.DetailPane);

		this._sut.SelectedPlace.Value = this.Info;
		this._sut.SelectedPlace.Value = null;

		this._sut.CurrentPlace.Value.ShouldBeSameAs(this.Info);
	}

	/// <summary>
	/// 追加した項目は固定されたタグの手前に入り、外した項目は「追加できる項目」の元の位置に戻ることを検証します。
	/// </summary>
	[Fact]
	public void DetailPane_AddAndRemove_UpdatesConfig() {
		Add(this.DetailPane, DisplayItemIds.FileCount);

		this._config.DetailPaneItems.Value.ShouldNotBeNull()[^2..].Select(x => x.Item).ShouldBe([DisplayItemIds.FileCount, DisplayItemIds.Tags]);
		this.DetailPane.CanReset.Value.ShouldBeTrue();

		Remove(this.DetailPane, DisplayItemIds.FileName);
		Remove(this.DetailPane, DisplayItemIds.Tags);

		this.DetailPane.AvailableItems.Select(x => x.ItemId).ShouldBe([DisplayItemIds.FileName, DisplayItemIds.Duration, DisplayItemIds.Tags]);
		this._config.DetailPaneItems.Value.ShouldNotBeNull().Select(x => x.Item).ShouldNotContain(DisplayItemIds.Tags);

		Add(this.DetailPane, DisplayItemIds.Tags);
		Add(this.DetailPane, DisplayItemIds.FileName);
		this._config.DetailPaneItems.Value.ShouldNotBeNull()[^2..].Select(x => x.Item).ShouldBe([DisplayItemIds.FileName, DisplayItemIds.Tags]);
	}

	/// <summary>
	/// タグは動かせず、ほかの項目もタグより下へは動かないことを検証します。
	/// </summary>
	[Fact]
	public void DetailPane_TagsStayAtBottom() {
		var tags = this.DetailPane.Items[^1];
		tags.IsPinned.ShouldBeTrue();
		tags.MoveUpCommand.CanExecute().ShouldBeFalse();
		var last = this.DetailPane.Items[^2];
		last.MoveDownCommand.CanExecute().ShouldBeFalse();
		this.DetailPane.Items[0].MoveUpCommand.CanExecute().ShouldBeFalse();

		this.DetailPane.MoveItem(this.DetailPane.Items.Count - 1, 0);
		this._config.DetailPaneItems.Value.ShouldBeNull();

		// 一覧のいちばん下へドラッグしたときは、タグの手前に置く
		this.DetailPane.MoveItem(0, this.DetailPane.Items.Count - 1);
		this._config.DetailPaneItems.Value.ShouldNotBeNull()[^2..].Select(x => x.Item).ShouldBe([DisplayItemIds.Preview, DisplayItemIds.Tags]);
	}

	/// <summary>
	/// プレビュー項目を外して追加し直し、位置を動かせることを検証します。
	/// </summary>
	[Fact]
	public void DetailPane_PreviewCanBeRemovedReaddedAndMoved() {
		Remove(this.DetailPane, DisplayItemIds.Preview);
		this.DetailPane.AvailableItems[0].ItemId.ShouldBe(DisplayItemIds.Preview);

		Add(this.DetailPane, DisplayItemIds.Preview);
		this._config.DetailPaneItems.Value.ShouldNotBeNull()[^2..].Select(x => x.Item).ShouldBe([DisplayItemIds.Preview, DisplayItemIds.Tags]);

		var previewIndex = this.DetailPane.Items.Select(x => x.ItemId).ToList().IndexOf(DisplayItemIds.Preview);
		this.DetailPane.MoveItem(previewIndex, 0);
		this._config.DetailPaneItems.Value.ShouldNotBeNull()[0].Item.ShouldBe(DisplayItemIds.Preview);
	}

	/// <summary>
	/// 上下のボタンで 1 つずつ動き、動かせる方向だけボタンが使えることを検証します。
	/// </summary>
	[Fact]
	public void MoveCommands_MoveOneStep() {
		var row = this.Overlay.Items[0];

		row.MoveDownCommand.Execute(Unit.Default);
		this.Overlay.Items.Select(x => x.ItemId).ShouldBe([DisplayItemIds.Duration, DisplayItemIds.MediaType, DisplayItemIds.FileCount]);
		row.MoveUpCommand.CanExecute().ShouldBeTrue();
		row.MoveDownCommand.Execute(Unit.Default);
		row.MoveDownCommand.CanExecute().ShouldBeFalse();
		row.MoveUpCommand.Execute(Unit.Default);

		this._config.OverlayItems.Value.ShouldNotBeNull().Select(x => x.Item).ShouldBe([DisplayItemIds.Duration, DisplayItemIds.MediaType, DisplayItemIds.FileCount]);
	}

	/// <summary>
	/// 重ねる位置を変えると設定に反映し、画面側の選択が外れただけでは変えないことを検証します。
	/// </summary>
	[Fact]
	public void Overlay_CornerChange_UpdatesConfig() {
		var row = this.Overlay.Items[0];
		row.CanSelectCorner.ShouldBeTrue();
		row.CornerOptions.Select(x => x.Value).ShouldBe(Enum.GetValues<OverlayCorner>());

		row.SelectedCorner.Value = null;
		this._config.OverlayItems.Value.ShouldBeNull();

		row.SelectedCorner.Value = row.CornerOptions[2];
		this._config.OverlayItems.Value.ShouldNotBeNull()[0].ShouldBe(new OverlayItemPlacement(DisplayItemIds.MediaType, OverlayCorner.BottomLeft));

		row.SelectedCorner.Value = null;
		this.Overlay.MoveItem(0, 1);
		this._config.OverlayItems.Value.ShouldNotBeNull()[1].ShouldBe(new OverlayItemPlacement(DisplayItemIds.MediaType, OverlayCorner.BottomLeft));
	}

	/// <summary>
	/// 初期状態で重ねている項目を外して足し直すと元の角に戻り、それ以外は、空いている左上に足すことを検証します。
	/// </summary>
	[Fact]
	public void Overlay_AddedItem_UsesDefaultCorner() {
		Remove(this.Overlay, DisplayItemIds.Duration);
		Add(this.Overlay, DisplayItemIds.Rate);
		Add(this.Overlay, DisplayItemIds.Duration);

		this._config.OverlayItems.Value.ShouldNotBeNull()[^2..].ShouldBe([
			new OverlayItemPlacement(DisplayItemIds.Rate, OverlayCorner.TopLeft),
			new OverlayItemPlacement(DisplayItemIds.Duration, OverlayCorner.BottomRight),
		]);
	}

	/// <summary>
	/// 足した項目は新しい行になり、「上と同じ行」を押すと、すぐ上の項目の行に加わることを検証します。
	/// </summary>
	[Fact]
	public void Info_JoinPrevious_ChangesRows() {
		Add(this.Info, DisplayItemIds.FileSize);
		this.SavedRowsText.ShouldBe("FileName+Favorite/DisplayTime+Resolution/FileSize");

		this.Info.Items[^1].JoinsPrevious.Value = true;
		this.SavedRowsText.ShouldBe("FileName+Favorite/DisplayTime+Resolution+FileSize");

		this.Info.Items[1].JoinsPrevious.Value = false;
		this.SavedRowsText.ShouldBe("FileName/Favorite/DisplayTime+Resolution+FileSize");

		this.Info.Items[0].CanJoinPrevious.Value.ShouldBeFalse();
		this.Info.Items.Skip(1).ShouldAllBe(x => x.CanJoinPrevious.Value);
	}

	/// <summary>
	/// 並べ替えても、動かした項目と関係のない行のつながりが変わらないことを検証します。
	/// </summary>
	/// <param name="oldIndex">動かす項目の位置</param>
	/// <param name="newIndex">動かす先の位置</param>
	/// <param name="expected">動かしたあとの行</param>
	[Theory]
	[InlineData(0, 1, "Favorite+FileName/DisplayTime+Resolution")]
	[InlineData(0, 3, "Favorite/DisplayTime+Resolution/FileName")]
	[InlineData(0, 2, "Favorite/DisplayTime+FileName+Resolution")]
	[InlineData(2, 1, "FileName+DisplayTime+Favorite/Resolution")]
	[InlineData(2, 0, "DisplayTime/FileName+Favorite/Resolution")]
	[InlineData(3, 0, "Resolution/FileName+Favorite/DisplayTime")]
	public void Info_MoveItem_KeepsOtherRows(int oldIndex, int newIndex, string expected) {
		this.Info.MoveItem(oldIndex, newIndex);

		this.InfoText.ShouldBe(expected);
		this.SavedRowsText.ShouldBe(expected);
	}

	/// <summary>
	/// 行の先頭を外すと次の項目が先頭を引き継ぎ、すべて外すと空の設定を保存することを検証します。
	/// </summary>
	[Fact]
	public void Info_Remove_HandsOverRowStart() {
		Remove(this.Info, DisplayItemIds.DisplayTime);
		this.SavedRowsText.ShouldBe("FileName+Favorite/Resolution");

		Remove(this.Info, DisplayItemIds.FileName);
		this.SavedRowsText.ShouldBe("Favorite/Resolution");

		Remove(this.Info, DisplayItemIds.Favorite);
		Remove(this.Info, DisplayItemIds.Resolution);
		this._config.InfoRows.Value.ShouldNotBeNull().ShouldBeEmpty();
		this.Info.IsEmpty.Value.ShouldBeTrue();
	}

	/// <summary>
	/// ツールチップの項目の追加・並べ替え・取り外しが設定に反映され、角や行の指定は出ないことを検証します。
	/// </summary>
	[Fact]
	public void ToolTip_Operations_UpdateConfig() {
		Add(this.ToolTip, DisplayItemIds.Tags);
		this.ToolTip.MoveItem(3, 0);
		Remove(this.ToolTip, DisplayItemIds.DisplayTime);

		this._config.ToolTipItems.Value.ShouldNotBeNull().Select(x => x.Item).ShouldBe([DisplayItemIds.Tags, DisplayItemIds.FilePath, DisplayItemIds.Resolution]);
		this.ToolTip.Items.ShouldAllBe(x => !x.IsPinned && !x.CanSelectCorner && !x.CanJoinPrevious.Value);

		this.ToolTip.ResetCommand.Execute(Unit.Default);
		this._config.ToolTipItems.Value.ShouldBeNull();
		this.ToolTip.Items.Select(x => x.ItemId).ShouldBe(DisplayItemCatalog.DefaultToolTipItems);
	}

	/// <summary>
	/// ステータスバーの項目も、ツールチップと同じ操作で設定に反映され、すべて外した状態と初期状態を区別することを検証します。
	/// </summary>
	[Fact]
	public void StatusBar_Operations_UpdateConfig() {
		Add(this.StatusBar, DisplayItemIds.Rate);
		this.StatusBar.MoveItem(5, 1);
		Remove(this.StatusBar, DisplayItemIds.DisplayTime);

		this._config.StatusBarItems.Value.ShouldNotBeNull().Select(x => x.Item)
			.ShouldBe([DisplayItemIds.FileName, DisplayItemIds.Rate, DisplayItemIds.Resolution, DisplayItemIds.Duration, DisplayItemIds.FileSize]);
		this.StatusBar.Items.ShouldAllBe(x => !x.IsPinned && !x.CanSelectCorner && !x.CanJoinPrevious.Value);
		this._config.ToolTipItems.Value.ShouldBeNull();

		foreach (var itemId in this.StatusBar.Items.Select(x => x.ItemId).ToArray()) {
			Remove(this.StatusBar, itemId);
		}
		this._config.StatusBarItems.Value.ShouldNotBeNull().ShouldBeEmpty();
		this.StatusBar.IsEmpty.Value.ShouldBeTrue();

		this.StatusBar.ResetCommand.Execute(Unit.Default);
		this._config.StatusBarItems.Value.ShouldBeNull();
		this.StatusBar.Items.Select(x => x.ItemId).ShouldBe(DisplayItemCatalog.DefaultStatusBarItems);
	}

	/// <summary>
	/// 初期状態に戻すと、その場所の設定だけが消えることを検証します。
	/// </summary>
	[Fact]
	public void Reset_ClearsOnlyCurrentPlace() {
		Remove(this.Info, DisplayItemIds.FileName);
		Remove(this.Overlay, DisplayItemIds.MediaType);

		this.Info.ResetCommand.Execute(Unit.Default);

		this._config.InfoRows.Value.ShouldBeNull();
		this.InfoText.ShouldBe("FileName+Favorite/DisplayTime+Resolution");
		this.Info.AvailableItems.Select(x => x.ItemId).ShouldNotContain(DisplayItemIds.FileName);
		this.Info.CanReset.Value.ShouldBeFalse();
		this._config.OverlayItems.Value.ShouldNotBeNull();
		this.Overlay.CanReset.Value.ShouldBeTrue();
	}

	/// <summary>
	/// 1 回の操作では、設定が 1 回だけ変わることを検証します。カードは設定が変わるたびに作り直されるためです。
	/// </summary>
	[Fact]
	public void Operations_ChangeConfigOnce() {
		var count = 0;
		using var subscription = this._config.InfoRows.Skip(1).Subscribe(_ => count++);

		this.Info.MoveItem(0, 3);
		count.ShouldBe(1);
		Remove(this.Info, DisplayItemIds.DisplayTime);
		count.ShouldBe(2);
		Add(this.Info, DisplayItemIds.DisplayTime);
		count.ShouldBe(3);
	}

	/// <summary>
	/// 画面に並んでいる項目を、比べやすい「同じ行+同じ行/次の行」の形で取得します。
	/// </summary>
	private string InfoText {
		get {
			return string.Concat(this.Info.Items.Select((x, i) => (i == 0 ? string.Empty : x.JoinsPrevious.Value ? "+" : "/") + x.ItemId));
		}
	}

	/// <summary>
	/// 設定に保存した行を、<see cref="InfoText"/> と同じ形で取得します。
	/// </summary>
	private string SavedRowsText {
		get {
			return string.Join('/', this._config.InfoRows.Value.ShouldNotBeNull().Select(x => string.Join('+', x.Select(y => y.Item))));
		}
	}

	/// <summary>
	/// 「追加できる項目」の項目を追加します。
	/// </summary>
	/// <param name="place">場所</param>
	/// <param name="itemId">項目の ID</param>
	private static void Add(DisplayItemPlaceViewModel place, string itemId) {
		place.AvailableItems.Single(x => x.ItemId == itemId).AddCommand.Execute(Unit.Default);
	}

	/// <summary>
	/// 「表示する項目」の項目を外します。
	/// </summary>
	/// <param name="place">場所</param>
	/// <param name="itemId">項目の ID</param>
	private static void Remove(DisplayItemPlaceViewModel place, string itemId) {
		place.Items.Single(x => x.ItemId == itemId).RemoveCommand.Execute(Unit.Default);
	}
}