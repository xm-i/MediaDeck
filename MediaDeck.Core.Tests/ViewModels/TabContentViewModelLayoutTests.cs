using MediaDeck.ViewModels;
using R3;
using Shouldly;

namespace MediaDeck.Core.Tests.ViewModels;

/// <summary>
/// <see cref="TabContentViewModel"/> の左ペインレイアウト計算ロジックの単体テスト。
/// </summary>
public sealed class TabContentViewModelLayoutTests {
	/// <summary>
	/// 並べ替え・グループ・フィルターの配置組み合わせ（全 8 通り）について、左ペイン項目の有無判定を検証します。
	/// </summary>
	/// <param name="sortInToolbar">並べ替えをツールバーに置くかどうか。</param>
	/// <param name="groupInToolbar">グループをツールバーに置くかどうか。</param>
	/// <param name="filterInToolbar">フィルターをツールバーに置くかどうか。</param>
	/// <param name="expected">期待される判定結果。</param>
	[Theory]
	[InlineData(true, true, true, false)]
	[InlineData(true, true, false, true)]
	[InlineData(true, false, true, true)]
	[InlineData(true, false, false, true)]
	[InlineData(false, true, true, true)]
	[InlineData(false, true, false, true)]
	[InlineData(false, false, true, true)]
	[InlineData(false, false, false, true)]
	public void HasLeftPaneItems_AllCombinations_ReturnsExpected(
		bool sortInToolbar,
		bool groupInToolbar,
		bool filterInToolbar,
		bool expected) {
		var actual = TabContentViewModel.HasLeftPaneItems(sortInToolbar, groupInToolbar, filterInToolbar);

		actual.ShouldBe(expected);
	}

	/// <summary>
	/// 全項目をツールバーに置いたとき、スプリッター高さと下段最小高さを差し引かず利用可能高さをそのまま返すことを検証します。
	/// </summary>
	/// <param name="containerHeight">コンテナの高さ。</param>
	/// <param name="verticalPadding">上下パディング合計。</param>
	/// <param name="expected">期待される最大高さ。</param>
	[Theory]
	[InlineData(582.0, 4.0, 578.0)]
	[InlineData(582.666687, 4.0, 578.666687)]
	public void CalculateRepositoryPaneMaxHeight_NoLeftPaneItems_IgnoresSplitterAndSortFilterMinHeight(
		double containerHeight,
		double verticalPadding,
		double expected) {
		var actual = TabContentViewModel.CalculateRepositoryPaneMaxHeight(
			containerHeight,
			verticalPadding,
			splitterHeight: 8.0,
			minRepositoryHeight: 100.0,
			minSortFilterHeight: TabContentViewModel.SortFilterPaneMinHeight,
			hasLeftPaneItems: false);

		actual.ShouldBe(expected, 1e-6);
	}

	/// <summary>
	/// 左ペインに項目があるとき、スプリッター高さと下段最小高さを差し引いた最大高さを返すことを検証します。
	/// </summary>
	[Fact]
	public void CalculateRepositoryPaneMaxHeight_WithLeftPaneItems_SubtractsSplitterAndSortFilterMinHeight() {
		const double containerHeight = 582.0;
		const double verticalPadding = 4.0;
		const double splitterHeight = 8.0;
		const double minRepositoryHeight = 100.0;
		const double minSortFilterHeight = TabContentViewModel.SortFilterPaneMinHeight;

		var actual = TabContentViewModel.CalculateRepositoryPaneMaxHeight(
			containerHeight,
			verticalPadding,
			splitterHeight,
			minRepositoryHeight,
			minSortFilterHeight,
			hasLeftPaneItems: true);

		actual.ShouldBe(290.0);
		(actual + splitterHeight + minSortFilterHeight + verticalPadding).ShouldBe(containerHeight);
	}

	/// <summary>
	/// コンテナ高さが最小高さ合計を下回る場合に、リポジトリ領域の最小高さで下限クランプされることを検証します。
	/// </summary>
	/// <param name="containerHeight">コンテナの高さ。</param>
	/// <param name="hasLeftPaneItems">左ペインに項目があるかどうか。</param>
	[Theory]
	[InlineData(350.0, true)]
	[InlineData(80.0, false)]
	public void CalculateRepositoryPaneMaxHeight_SmallContainer_ClampsToMinRepositoryHeight(
		double containerHeight,
		bool hasLeftPaneItems) {
		const double minRepositoryHeight = 100.0;

		var actual = TabContentViewModel.CalculateRepositoryPaneMaxHeight(
			containerHeight,
			verticalPadding: 4.0,
			splitterHeight: 8.0,
			minRepositoryHeight: minRepositoryHeight,
			minSortFilterHeight: TabContentViewModel.SortFilterPaneMinHeight,
			hasLeftPaneItems: hasLeftPaneItems);

		actual.ShouldBe(minRepositoryHeight);
		actual.ShouldBeGreaterThanOrEqualTo(minRepositoryHeight);
	}

	/// <summary>
	/// コンテナ高さが 0 以下または非有限値のときに <see cref="double.PositiveInfinity"/> を返すことを検証します。
	/// </summary>
	/// <param name="containerHeight">異常なコンテナ高さ。</param>
	[Theory]
	[InlineData(0)]
	[InlineData(-100)]
	[InlineData(double.NaN)]
	[InlineData(double.PositiveInfinity)]
	[InlineData(double.NegativeInfinity)]
	public void CalculateRepositoryPaneMaxHeight_InvalidContainerHeight_ReturnsPositiveInfinity(double containerHeight) {
		var actual = TabContentViewModel.CalculateRepositoryPaneMaxHeight(
			containerHeight,
			verticalPadding: 4.0,
			splitterHeight: 8.0,
			minRepositoryHeight: 100.0,
			minSortFilterHeight: TabContentViewModel.SortFilterPaneMinHeight,
			hasLeftPaneItems: true);

		double.IsPositiveInfinity(actual).ShouldBeTrue();
	}

	/// <summary>
	/// 補助引数に負数または非有限値が渡されても 0 として安全に計算されることを検証します。
	/// </summary>
	/// <param name="invalidValue">負数または非有限値。</param>
	[Theory]
	[InlineData(-10.0)]
	[InlineData(double.NaN)]
	[InlineData(double.PositiveInfinity)]
	[InlineData(double.NegativeInfinity)]
	public void CalculateRepositoryPaneMaxHeight_InvalidAuxiliaryValues_TreatedAsZero(double invalidValue) {
		var actual = TabContentViewModel.CalculateRepositoryPaneMaxHeight(
			containerHeight: 582.0,
			verticalPadding: invalidValue,
			splitterHeight: invalidValue,
			minRepositoryHeight: invalidValue,
			minSortFilterHeight: invalidValue,
			hasLeftPaneItems: true);

		actual.ShouldBe(582.0);
	}

	/// <summary>
	/// 拡大率 150% 起動時の縮小シナリオで、保存済み高さが親高さを超えていても 1 パスで収束しドリフトしないことを検証します。
	/// </summary>
	/// <param name="hasLeftPaneItems">左ペインに項目があるかどうか。</param>
	[Theory]
	[InlineData(false)]
	[InlineData(true)]
	public void CalculateRepositoryPaneMaxHeight_At150PercentStartupScenario_ConvergesWithoutDrift(bool hasLeftPaneItems) {
		const double parentHeight = 582.0;
		const double verticalPadding = 4.0;
		const double minRepositoryHeight = 100.0;
		const double savedRepositoryHeight = 500.0;
		var splitterHeight = hasLeftPaneItems ? 8.0 : 0.0;
		var minSortFilterHeight = hasLeftPaneItems ? TabContentViewModel.SortFilterPaneMinHeight : 0.0;

		var firstPassMaxHeight = TabContentViewModel.CalculateRepositoryPaneMaxHeight(
			parentHeight,
			verticalPadding,
			splitterHeight,
			minRepositoryHeight,
			minSortFilterHeight,
			hasLeftPaneItems);
		var effectiveRepositoryHeight = Math.Clamp(savedRepositoryHeight, minRepositoryHeight, firstPassMaxHeight);
		var effectiveRowSum = effectiveRepositoryHeight + splitterHeight + minSortFilterHeight + verticalPadding;

		var secondPassMaxHeight = TabContentViewModel.CalculateRepositoryPaneMaxHeight(
			parentHeight,
			verticalPadding,
			splitterHeight,
			minRepositoryHeight,
			minSortFilterHeight,
			hasLeftPaneItems);

		effectiveRowSum.ShouldBeLessThanOrEqualTo(parentHeight);
		secondPassMaxHeight.ShouldBe(firstPassMaxHeight);
	}

	/// <summary>
	/// ペインの表示状態に応じた列の最小幅（表示中は既定の最小幅、隠しているときは 0）を検証します。
	/// </summary>
	[Fact]
	public void GetPaneMinWidth_ReturnsZeroOnlyWhenHidden() {
		TabContentViewModel.GetPaneMinWidth(true).ShouldBe(TabContentViewModel.PaneMinWidth);
		TabContentViewModel.GetPaneMinWidth(false).ShouldBe(0);
	}

	/// <summary>
	/// ペインを隠すと列の幅が 0 になり、保存された幅は残って、戻すと元の幅で開くことを検証します。
	/// </summary>
	[Fact]
	public void CreatePaneColumnWidth_HideAndShow_KeepsSavedWidth() {
		using var disposables = new CompositeDisposable();
		var paneWidth = new ReactiveProperty<double>(320).AddTo(disposables);
		var isOpen = new ReactiveProperty<bool>(true).AddTo(disposables);

		var columnWidth = TabContentViewModel.CreatePaneColumnWidth(paneWidth, isOpen, disposables);
		columnWidth.Value.ShouldBe(320);

		isOpen.Value = false;
		columnWidth.Value.ShouldBe(0);
		paneWidth.Value.ShouldBe(320);

		isOpen.Value = true;
		columnWidth.Value.ShouldBe(320);
		paneWidth.Value.ShouldBe(320);
	}

	/// <summary>
	/// 隠した状態で作ると列の幅が 0 になり、保存された幅は変わらないことを検証します。
	/// </summary>
	[Fact]
	public void CreatePaneColumnWidth_InitiallyHidden_StartsAtZero() {
		using var disposables = new CompositeDisposable();
		var paneWidth = new ReactiveProperty<double>(280).AddTo(disposables);
		var isOpen = new ReactiveProperty<bool>(false).AddTo(disposables);

		var columnWidth = TabContentViewModel.CreatePaneColumnWidth(paneWidth, isOpen, disposables);

		columnWidth.Value.ShouldBe(0);
		paneWidth.Value.ShouldBe(280);

		isOpen.Value = true;
		columnWidth.Value.ShouldBe(280);
	}

	/// <summary>
	/// 表示中に列の幅を変える（スプリッター操作）と保存された幅へ書き戻され、隠しているあいだや不正な値では書き戻されないことを検証します。
	/// </summary>
	[Fact]
	public void CreatePaneColumnWidth_ColumnResize_WritesBackOnlyWhenOpenAndValid() {
		using var disposables = new CompositeDisposable();
		var paneWidth = new ReactiveProperty<double>(250).AddTo(disposables);
		var isOpen = new ReactiveProperty<bool>(true).AddTo(disposables);
		var columnWidth = TabContentViewModel.CreatePaneColumnWidth(paneWidth, isOpen, disposables);

		columnWidth.Value = 300;
		paneWidth.Value.ShouldBe(300);

		columnWidth.Value = 0;
		paneWidth.Value.ShouldBe(300);
		columnWidth.Value = double.NaN;
		paneWidth.Value.ShouldBe(300);

		isOpen.Value = false;
		columnWidth.Value = 180;
		paneWidth.Value.ShouldBe(300);

		isOpen.Value = true;
		columnWidth.Value.ShouldBe(300);
	}

	/// <summary>
	/// 表示中に保存された幅が変わると（別のタブの状態の反映など）、列の幅も追従することを検証します。
	/// </summary>
	[Fact]
	public void CreatePaneColumnWidth_SavedWidthChange_UpdatesColumnOnlyWhenOpen() {
		using var disposables = new CompositeDisposable();
		var paneWidth = new ReactiveProperty<double>(250).AddTo(disposables);
		var isOpen = new ReactiveProperty<bool>(true).AddTo(disposables);
		var columnWidth = TabContentViewModel.CreatePaneColumnWidth(paneWidth, isOpen, disposables);

		paneWidth.Value = 360;
		columnWidth.Value.ShouldBe(360);

		isOpen.Value = false;
		paneWidth.Value = 400;
		columnWidth.Value.ShouldBe(0);

		isOpen.Value = true;
		columnWidth.Value.ShouldBe(400);
	}
}