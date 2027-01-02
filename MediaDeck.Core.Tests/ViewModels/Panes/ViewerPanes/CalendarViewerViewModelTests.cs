using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces.Services;
using MediaDeck.Composition.Stores.Config.Model;
using MediaDeck.Core.Models.Files.Calendar;
using MediaDeck.Core.Models.Files.SearchConditions;
using MediaDeck.ViewModels.Panes.ViewerPanes;
using Microsoft.Extensions.DependencyInjection;
using R3;
using Shouldly;

namespace MediaDeck.Core.Tests.ViewModels.Panes.ViewerPanes;

/// <summary>
/// <see cref="CalendarViewerViewModel"/> と <see cref="LibraryFileSelector"/> の結合テスト。
/// </summary>
[Collection(FileNotificationsCollection.Name)]
public sealed class CalendarViewerViewModelTests {
	/// <summary>
	/// 検索が終わると、今日に最も近いファイルのある月を開き、件数・マス・年月の一覧を出すことを検証します。
	/// </summary>
	[Fact]
	public void Search_ShowsNearestMonthWithItems() {
		using var env = new ViewerTestEnvironment();
		env.Seed((1, new DateTime(2026, 9, 3)), (2, new DateTime(2026, 9, 3)), (3, new DateTime(2026, 9, 5)), (4, new DateTime(2025, 1, 1)), (5, null));
		env.Calendar.Title.Value.ShouldBeEmpty();

		env.Reload();

		env.Calendar.Title.Value.ShouldBe("2026年9月");
		env.Calendar.CountText.Value.ShouldBe("Common_ItemCountFormat[3]");
		env.GetCell(3).Count.ShouldBe(2);
		var thumbnail = env.GetCell(3).Thumbnail.ShouldNotBeNull();
		thumbnail.Uri.ShouldEndWith("/1.webp");
		thumbnail.MediaType.ShouldBe(MediaType.Image);
		(thumbnail.SourceWidth, thumbnail.SourceHeight).ShouldBe((32, 16));
		env.GetCell(4).HasItems.ShouldBeFalse();
		env.Calendar.IndexItems.Value.Select(x => x.Period).ShouldBe([new CalendarPeriod(2025), new CalendarPeriod(2026), new CalendarPeriod(2026, 9)]);
		env.Calendar.SelectedIndexItem.Value.ShouldNotBeNull().Period.ShouldBe(new CalendarPeriod(2026, 9));
		env.Calendar.HasUndatedItems.Value.ShouldBeTrue();
		env.Calendar.ShowInListText.Value.ShouldBe("Calendar_ShowInListFormat[2026年9月]");
		env.Calendar.CanShowInList.Value.ShouldBeTrue();
	}

	/// <summary>
	/// ファイルが 1 件もなければ、今月を開くことを検証します。
	/// </summary>
	[Fact]
	public void Search_WithoutItems_ShowsCurrentMonth() {
		using var env = new ViewerTestEnvironment();
		env.Reload();

		env.Calendar.Title.Value.ShouldBe("2026年11月");
		env.Calendar.CanShowInList.Value.ShouldBeFalse();
		env.Calendar.IndexItems.Value.ShouldBeEmpty();
		env.Calendar.HasUndatedItems.Value.ShouldBeFalse();
		env.Calendar.DayCells.Value.Where(x => x.IsToday).ShouldHaveSingleItem().Date.ShouldBe(new DateOnly(2026, 11, 16));
	}

	/// <summary>
	/// 検索条件とフィルターで絞り込まれた結果だけを数え、見ていた月に 1 件もなくなれば近い月に移ることを検証します。
	/// 結果が変わらない再読み込みでは、ファイルのない月を見ていてもその月のままにします。
	/// </summary>
	[Fact]
	public void Search_MovesToNearestMonthOnlyWhenResultsChanged() {
		using var env = new ViewerTestEnvironment();
		env.Seed((1, new DateTime(2026, 11, 3)), (2, new DateTime(2026, 6, 3)));
		env.Reload();
		env.Calendar.Title.Value.ShouldBe("2026年11月");

		env.Calendar.NextCommand.Execute(Unit.Default);
		env.WaitForCells(new DateOnly(2026, 12, 1));
		env.Reload();
		env.Calendar.Title.Value.ShouldBe("2026年12月");

		env.UpdateConditions(list => list.Add(new WordSearchCondition { Word = "2.jpg" }));
		env.WaitUntil(() => env.Calendar.Title.Value == "2026年6月");
		env.Calendar.CountText.Value.ShouldBe("Common_ItemCountFormat[1]");
	}

	/// <summary>
	/// 前後の月・今日・年月の一覧・年表示のカードからの移動を検証します。
	/// </summary>
	[Fact]
	public void Navigation_MovesBetweenMonthsAndYears() {
		using var env = new ViewerTestEnvironment();
		env.Seed((1, new DateTime(2026, 1, 3)), (2, new DateTime(2024, 6, 3)), (3, new DateTime(2024, 2, 3)));
		env.Reload();
		env.Calendar.Title.Value.ShouldBe("2026年1月");

		env.Calendar.PreviousCommand.Execute(Unit.Default);
		env.Calendar.Title.Value.ShouldBe("2025年12月");
		env.Calendar.TodayCommand.Execute(Unit.Default);
		env.Calendar.Title.Value.ShouldBe("2026年11月");
		// ホイールをまとめて回すと、一度に複数の月を移る
		env.Calendar.MoveBy(3);
		env.Calendar.Title.Value.ShouldBe("2027年2月");
		env.Calendar.MoveBy(-14);
		env.Calendar.Title.Value.ShouldBe("2025年12月");

		// 月表示で年を選ぶと、その年のファイルのある最も新しい月に移る
		env.Calendar.OpenIndexItem(env.Calendar.IndexItems.Value.Single(x => x.Period == new CalendarPeriod(2024)));
		env.Calendar.Title.Value.ShouldBe("2024年6月");

		env.Calendar.SelectedDisplayMode.Value = env.Calendar.DisplayModes.Single(x => x.Value == CalendarDisplayMode.Year);
		env.Calendar.IsYearMode.Value.ShouldBeTrue();
		env.TabState.ViewerState.CalendarDisplayMode.Value.ShouldBe(CalendarDisplayMode.Year);
		env.Calendar.Title.Value.ShouldBe("Calendar_YearFormat[2024]");
		env.Calendar.CountText.Value.ShouldBe("Common_ItemCountFormat[2]");
		env.Calendar.MonthCards.Value.Count.ShouldBe(12);
		env.Calendar.SelectedIndexItem.Value.ShouldNotBeNull().Period.ShouldBe(new CalendarPeriod(2024));
		env.Calendar.NextCommand.Execute(Unit.Default);
		env.Calendar.Title.Value.ShouldBe("Calendar_YearFormat[2025]");
		env.Calendar.MoveBy(-2);
		env.Calendar.Title.Value.ShouldBe("Calendar_YearFormat[2023]");

		env.Calendar.OpenMonth(new DateOnly(2024, 2, 1));
		env.Calendar.IsYearMode.Value.ShouldBeFalse();
		env.Calendar.Title.Value.ShouldBe("2024年2月");
		env.WaitForCells(new DateOnly(2024, 2, 1));
		env.GetCell(3).HasItems.ShouldBeTrue();
	}

	/// <summary>
	/// 表せる日付の端では、それより先に移らないことを検証します。
	/// </summary>
	[Fact]
	public void Navigation_StopsAtDateLimits() {
		using var env = new ViewerTestEnvironment();
		env.Reload();

		env.Calendar.OpenMonth(new DateOnly(9999, 12, 1));
		env.Calendar.NextCommand.Execute(Unit.Default);
		env.Calendar.Title.Value.ShouldBe("9999年12月");
		env.WaitForCells(new DateOnly(9999, 12, 1));

		env.Calendar.OpenMonth(new DateOnly(1, 1, 1));
		env.Calendar.PreviousCommand.Execute(Unit.Default);
		env.Calendar.Title.Value.ShouldBe("0001年1月");
		env.WaitForCells(new DateOnly(1, 1, 1));
	}

	/// <summary>
	/// 日を選ぶと、一覧に読み込まれていないファイルも含めてその日のファイルが選択され、
	/// 検索し直しても選択が保たれ、月を移ると外れることを検証します。
	/// </summary>
	[Fact]
	public void SelectDay_SelectsFilesOfDay() {
		using var env = new ViewerTestEnvironment();
		env.RootProvider.GetRequiredService<SearchConfigModel>().MaxLoadCount.Value = 2;
		env.Seed((1, new DateTime(2026, 11, 3)), (2, new DateTime(2026, 11, 4)), (3, new DateTime(2026, 11, 4)));
		env.Reload();
		var loadedIds = env.Library.Files.Select(x => x.Id).ToArray();
		loadedIds.Length.ShouldBe(2);

		env.SelectDay(4);
		env.WaitForSelection(2, 3);
		env.Calendar.SelectedDayCell.Value.ShouldBeSameAs(env.GetCell(4));
		env.Calendar.ShowInListText.Value.ShouldBe("Calendar_ShowInListFormat[11月4日]");
		// 一覧にあるファイルは、一覧の ViewModel をそのまま使う
		var loaded = env.Calendar.MediaContentLibraryViewModel.Files.ToDictionary(x => x.FileModel.Id);
		foreach (var file in env.SelectedFiles.Where(x => loadedIds.Contains(x.FileModel.Id))) {
			file.ShouldBeSameAs(loaded[file.FileModel.Id]);
		}

		// 検索し直すと一覧の選択は外れるが、選んでいた日のファイルを選択し直す
		var before = env.SelectedFiles;
		env.Reload();
		env.WaitUntil(() => !ReferenceEquals(env.SelectedFiles, before) && env.SelectedFiles.Length == 2);
		env.Calendar.SelectedDayCell.Value.ShouldBeSameAs(env.GetCell(4));

		env.Calendar.NextCommand.Execute(Unit.Default);
		env.WaitForSelection();
		env.Calendar.ShowInListText.Value.ShouldBe("Calendar_ShowInListFormat[2026年12月]");
	}

	/// <summary>
	/// マスを作り直したときに届く、古いマスの選択の通知を無視することを検証します。
	/// </summary>
	[Fact]
	public void ChangeSelectedCell_IgnoresReplacedCells() {
		using var env = new ViewerTestEnvironment();
		env.Seed((1, new DateTime(2026, 11, 3)), (2, new DateTime(2026, 11, 4)));
		env.Reload();
		env.SelectDay(3);
		env.WaitForSelection(1);
		var oldCell = env.GetCell(3);
		var oldOtherCell = env.GetCell(4);

		env.Reload();
		env.WaitUntil(() => !ReferenceEquals(env.GetCell(3), oldCell));
		env.Calendar.ChangeSelectedCell(null, oldCell);
		env.Calendar.ChangeSelectedCell(oldOtherCell, null);
		env.Calendar.SelectedDayCell.Value.ShouldBeSameAs(env.GetCell(3));

		// 今のマスの選択を外したときは反映する
		env.Calendar.ChangeSelectedCell(null, env.GetCell(3));
		env.Calendar.SelectedDayCell.Value.ShouldBeNull();
		env.WaitForSelection();
	}

	/// <summary>
	/// 日を一覧表示すると、その日の条件を加えてグリッドに切り替わり、カレンダーに戻すと条件が外れて、見ていた月と日に戻ることを検証します。
	/// </summary>
	[Fact]
	public void ShowInList_AddsConditionAndReturningRestoresCalendar() {
		using var env = new ViewerTestEnvironment();
		env.Seed((1, new DateTime(2026, 11, 3)), (2, new DateTime(2026, 6, 4)), (3, new DateTime(2026, 6, 5)));
		env.Reload();
		env.Calendar.OpenMonth(new DateOnly(2026, 6, 1));
		env.WaitForCells(new DateOnly(2026, 6, 1));
		env.SelectDay(4);
		env.WaitForSelection(2);

		env.Calendar.ShowInListCommand.Execute(Unit.Default);

		env.ViewerSelector.SelectedViewerPane.Value.ShouldBe(env.ViewerSelector.WrapViewerViewModel);
		env.GetPeriods().ShouldBe([new CalendarPeriod(2026, 6, 4)]);
		env.WaitUntil(() => env.Library.TotalCount.Value == 1);
		env.SelectedFiles.ShouldBeEmpty();

		env.ViewerSelector.SelectedViewerPane.Value = env.Calendar;

		env.GetPeriods().ShouldBeEmpty();
		env.WaitUntil(() => env.Library.TotalCount.Value == 3);
		env.WaitForSelection(2);
		env.Calendar.Title.Value.ShouldBe("2026年6月");
		env.Calendar.IndexItems.Value.Count.ShouldBe(3);
		env.Calendar.SelectedDayCell.Value.ShouldBeSameAs(env.GetCell(4));
	}

	/// <summary>
	/// グリッドを隠しているときは、一覧表示するとリストに切り替わることを検証します。
	/// </summary>
	[Fact]
	public void ShowInList_GridIsHidden_SwitchesToList() {
		using var env = new ViewerTestEnvironment();
		env.RootProvider.GetRequiredService<UiConfigModel>().ShowWrapViewer.Value = false;
		env.Seed((1, new DateTime(2026, 11, 3)));
		env.Reload();

		env.Calendar.ShowInListCommand.Execute(Unit.Default);

		env.ViewerSelector.SelectedViewerPane.Value.ShouldBe(env.ViewerSelector.ListViewerViewModel);
	}

	/// <summary>
	/// 別のビューアを表示している間に検索が行われていれば、カレンダーに切り替えたときに数え直すことを検証します。
	/// </summary>
	[Fact]
	public void Show_CountsAgainWhenSearchedWhileHidden() {
		using var env = new ViewerTestEnvironment();
		env.Seed((1, new DateTime(2026, 11, 3)));
		env.Reload();
		env.ViewerSelector.SelectedViewerPane.Value = env.ViewerSelector.ListViewerViewModel;
		env.Seed((2, new DateTime(2026, 11, 4)));
		env.ReloadLibrary(2);
		env.Calendar.CountText.Value.ShouldBe("Common_ItemCountFormat[1]");

		env.ViewerSelector.SelectedViewerPane.Value = env.Calendar;

		env.WaitUntil(() => env.Calendar.CountText.Value == "Common_ItemCountFormat[2]");
	}

	/// <summary>
	/// 日付の基準を変えると、その基準で数え直し、タブの状態に残ることを検証します。
	/// </summary>
	[Fact]
	public void DateBasis_CountsBySelectedBasis() {
		using var env = new ViewerTestEnvironment();
		env.Seed((1, new DateTime(2026, 11, 3)), (2, null));
		env.Reload();
		env.Calendar.UndatedText.Value.ShouldBe("Group_TakenTime_None");
		env.Calendar.UndatedToolTip.Value.ShouldBe("Calendar_UndatedToolTip_TakenTime");

		env.Calendar.SelectedDateBasis.Value = env.Calendar.DateBases.Single(x => x.Value == CalendarDateBasis.CreationTime);

		// 作成日時は、どちらのファイルも 2020 年 5 月にしてある
		env.WaitUntil(() => env.Calendar.Title.Value == "2020年5月");
		env.Calendar.CountText.Value.ShouldBe("Common_ItemCountFormat[2]");
		env.Calendar.HasUndatedItems.Value.ShouldBeFalse();
		env.TabState.ViewerState.CalendarDateBasis.Value.ShouldBe(CalendarDateBasis.CreationTime);
	}

	/// <summary>
	/// 閲覧日時を基準にすると、日付のないファイルの文言が変わり、ほかのビューアで開いて戻ると検索し直さなくても増えることを検証します。
	/// </summary>
	[Fact]
	public void DateBasis_ViewedTime_CountsAgainWhenShown() {
		using var env = new ViewerTestEnvironment();
		env.Seed((1, new DateTime(2026, 11, 3)), (2, null));
		env.Reload();
		env.Calendar.SelectedDateBasis.Value = env.Calendar.DateBases.Single(x => x.Value == CalendarDateBasis.ViewedTime);
		env.WaitUntil(() => env.Calendar.UndatedCountText.Value == "Common_ItemCountFormat[2]");
		env.Calendar.UndatedText.Value.ShouldBe("Calendar_UndatedText_ViewedTime");
		env.Calendar.UndatedToolTip.Value.ShouldBe("Calendar_UndatedToolTip_ViewedTime");

		env.ViewerSelector.SelectedViewerPane.Value = env.ViewerSelector.DetailViewerViewModel;
		var history = env.RootProvider.GetRequiredService<IMediaViewHistoryService>();
		history.Record(2, MediaViewSource.DetailViewer);
		var saving = history.FlushAsync();
		env.WaitUntil(() => saving.IsCompletedSuccessfully);
		env.ViewerSelector.SelectedViewerPane.Value = env.Calendar;

		env.WaitUntil(() => env.Calendar.CountText.Value == "Common_ItemCountFormat[1]");
		env.Calendar.Title.Value.ShouldBe("2026年11月");
		env.Calendar.UndatedCountText.Value.ShouldBe("Common_ItemCountFormat[1]");
	}

	/// <summary>
	/// 日付のないファイルを一覧表示できることを検証します。
	/// </summary>
	[Fact]
	public void ShowUndatedInList_ShowsItemsWithoutDate() {
		using var env = new ViewerTestEnvironment();
		env.Seed((1, new DateTime(2026, 11, 3)), (2, null));
		env.Reload();

		env.Calendar.ShowUndatedInListCommand.Execute(Unit.Default);

		env.GetPeriods().ShouldBe([null]);
		env.WaitUntil(() => env.Library.TotalCount.Value == 1);
		env.Library.Files.ShouldHaveSingleItem().Id.ShouldBe(2);
	}
}