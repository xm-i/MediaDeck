using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces.MediaItemTypes.ViewModels;
using MediaDeck.Composition.Stores.State.Model;
using MediaDeck.MediaItemTypes.Base.Models;
using MediaDeck.ViewModels.Panes.ViewerPanes;
using Shouldly;

namespace MediaDeck.Core.Tests.ViewModels.Panes.ViewerPanes;

/// <summary>
/// <see cref="InternalViewerViewModel"/> と、詳細ビューアと共通の <see cref="MediaPreviewViewModel"/> の結合テスト。
/// </summary>
public sealed class InternalViewerViewModelTests {
	/// <summary>
	/// 一覧のファイルを開くと、そのファイルだけを選択して重ねて表示し、閉じても選択と元のビューアが残ることを検証します。
	/// </summary>
	[Fact]
	public void Open_FileInList_ShowsItUntilClosed() {
		using var env = CreateEnvironment(ViewerType.Wrap);
		var viewer = env.ViewerSelector.InternalViewer;
		var library = env.ViewerSelector.WrapViewerViewModel.MediaContentLibraryViewModel;
		library.SelectedFiles.Value = GetFiles(env);
		var file = GetFile(env, 2);

		viewer.Open(file.FileModel);

		viewer.IsOpen.Value.ShouldBeTrue();
		viewer.Preview.SelectedFile.Value.ShouldBeSameAs(file);
		viewer.FileName.Value.ShouldBe(Path.GetFileName(file.FilePath));
		library.SelectedFiles.Value.ShouldBe([file]);

		viewer.CloseViewer();

		viewer.IsOpen.Value.ShouldBeFalse();
		viewer.Preview.SelectedFile.Value.ShouldBeNull("動画の再生などを止めるため、表示を外す");
		library.SelectedFile.Value.ShouldBeSameAs(file);
		env.ViewerSelector.SelectedViewerPane.Value.ViewerType.ShouldBe(ViewerType.Wrap);
	}

	/// <summary>
	/// 開いている間は、下の詳細ビューアが同じファイルを二重に表示しないことを検証します。
	/// </summary>
	[Fact]
	public void Open_DeactivatesDetailViewerPreview() {
		using var env = CreateEnvironment(ViewerType.Detail);
		var viewer = env.ViewerSelector.InternalViewer;
		var detail = env.ViewerSelector.DetailViewerViewModel.Preview;
		var file = GetFile(env, 1);

		viewer.Open(file.FileModel);
		(detail.IsActive.Value, detail.SelectedFile.Value).ShouldBe((false, null));

		viewer.CloseViewer();
		detail.IsActive.Value.ShouldBeTrue();
		detail.SelectedFile.Value.ShouldBeSameAs(file);
	}

	/// <summary>
	/// 前後のファイルへの移動が、一覧の並びに沿い、端で止まることを検証します。
	/// </summary>
	[Fact]
	public void MoveSelection_FollowsListAndStopsAtEnds() {
		using var env = CreateEnvironment(ViewerType.Wrap);
		var viewer = env.ViewerSelector.InternalViewer;
		var files = GetFiles(env);
		viewer.Open(files[0].FileModel);

		viewer.Preview.MoveSelection(1);
		viewer.Preview.SelectedFile.Value.ShouldBeSameAs(files[1]);
		viewer.Preview.MoveSelection(5);
		viewer.Preview.SelectedFile.Value.ShouldBeSameAs(files[2]);
		viewer.Preview.MoveSelection(-5);
		viewer.Preview.SelectedFile.Value.ShouldBeSameAs(files[0]);
	}

	/// <summary>
	/// 検索結果にないファイル（閲覧履歴から開いたものなど）も読み込んで表示し、前後への移動では動かないことを検証します。
	/// </summary>
	[Fact]
	public void Open_FileOutsideList_LoadsAndShowsIt() {
		using var env = CreateEnvironment(ViewerType.Wrap);
		var viewer = env.ViewerSelector.InternalViewer;
		var model = GetFile(env, 3).FileModel;
		var library = env.ViewerSelector.WrapViewerViewModel.MediaContentLibraryViewModel;
		library.Files.Count.ShouldBe(3);
		env.Library.Files.Remove(model);
		env.WaitUntil(() => library.Files.Count == 2);

		viewer.Open(model);
		env.WaitUntil(() => viewer.Preview.SelectedFile.Value is not null);

		viewer.Preview.SelectedFile.Value!.FileModel.Id.ShouldBe(3);
		viewer.Preview.MoveSelection(1);
		viewer.Preview.SelectedFile.Value!.FileModel.Id.ShouldBe(3);
	}

	/// <summary>
	/// ビューアを切り替えたときと、検索し直したときは、内部ビューアを閉じることを検証します。
	/// </summary>
	[Fact]
	public void SwitchingViewerOrSearching_Closes() {
		using var env = CreateEnvironment(ViewerType.Wrap);
		var viewer = env.ViewerSelector.InternalViewer;

		viewer.Open(GetFile(env, 1).FileModel);
		env.ViewerSelector.SelectedViewerPane.Value = env.ViewerSelector.ListViewerViewModel;
		viewer.IsOpen.Value.ShouldBeFalse();

		viewer.Open(GetFile(env, 1).FileModel);
		env.ViewerSelector.WrapViewerViewModel.SearchConditionManagerViewModel.Reload();
		env.WaitUntil(() => !viewer.IsOpen.Value);
	}

	/// <summary>
	/// 右クリックメニューでは、MediaDeck の中で開くときは右クリックしたファイルだけを、外部プログラムでは選択中のすべてを対象にすることを検証します。
	/// </summary>
	/// <param name="executionType">実行方法。</param>
	/// <param name="expectedCount">対象になる件数。</param>
	[Theory]
	[InlineData(ExecutionType.Internal, 1)]
	[InlineData(ExecutionType.External, 3)]
	public void ResolveExecutionTargetFiles_InternalOpensOnlyClickedFile(ExecutionType executionType, int expectedCount) {
		using var env = CreateEnvironment(ViewerType.Wrap);
		var pane = env.ViewerSelector.WrapViewerViewModel;
		pane.MediaContentLibraryViewModel.SelectedFiles.Value = GetFiles(env);
		var program = new DefaultExecutionProgramObjectModel { MediaType = MediaType.Image };
		program.ExecutionType.Value = executionType;
		var file = GetFile(env, 2);

		var targets = pane.ResolveExecutionTargetFiles(program, file);

		targets.Length.ShouldBe(expectedCount);
		targets.ShouldContain(file);
	}

	/// <summary>
	/// スライドショーを始めるまでは進まず、始めると次のファイルへ進むことを検証します。
	/// </summary>
	[Fact]
	public void AdvanceSlideshow_OnlyWhileRunning() {
		using var env = CreateEnvironment(ViewerType.Wrap);
		var preview = env.ViewerSelector.InternalViewer.Preview;
		var files = GetFiles(env);
		env.ViewerSelector.InternalViewer.Open(files[0].FileModel);

		preview.AdvanceSlideshow(new Random(1)).ShouldBeFalse();
		preview.Slideshow.IsRandom.Value = false;
		preview.Slideshow.Start();
		preview.AdvanceSlideshow(new Random(1)).ShouldBeTrue();

		preview.SelectedFile.Value.ShouldBeSameAs(files[1]);
	}

	/// <summary>
	/// 評価を付けるのが表示中のファイルだけで、表示していないときは何もしないことを検証します。
	/// </summary>
	[Fact]
	public void ApplyRate_OnlyWhileShowingFile() {
		using var env = CreateEnvironment(ViewerType.Wrap);
		var viewer = env.ViewerSelector.InternalViewer;

		viewer.Preview.ApplyRate(4).ShouldBeNull();
		viewer.Open(GetFile(env, 1).FileModel);

		viewer.Preview.ApplyRate(4).ShouldNotBeNull();
	}

	/// <summary>
	/// 3 件の画像を読み込んだ環境を作ります。
	/// </summary>
	/// <param name="activeViewer">表示するビューア。</param>
	/// <returns>テスト環境。</returns>
	private static ViewerTestEnvironment CreateEnvironment(ViewerType activeViewer) {
		var env = new ViewerTestEnvironment(activeViewer);
		env.Seed((1, null), (2, null), (3, null));
		env.ReloadLibrary(3);
		var library = env.ViewerSelector.WrapViewerViewModel.MediaContentLibraryViewModel;
		env.WaitUntil(() => library.Files.Count == 3);
		return env;
	}

	/// <summary>
	/// 一覧のファイルを並び順に取得します。
	/// </summary>
	/// <param name="env">テスト環境。</param>
	/// <returns>ファイルの配列。</returns>
	private static IMediaItemViewModel[] GetFiles(ViewerTestEnvironment env) {
		// 画面用の一覧は CopyTo に対応していないため、列挙して配列にする
		return [.. env.ViewerSelector.WrapViewerViewModel.MediaContentLibraryViewModel.Files.Select(x => x)];
	}

	/// <summary>
	/// 一覧から ID でファイルを取得します。
	/// </summary>
	/// <param name="env">テスト環境。</param>
	/// <param name="id">ファイルの ID。</param>
	/// <returns>ファイル。</returns>
	private static IMediaItemViewModel GetFile(ViewerTestEnvironment env, long id) {
		return GetFiles(env).Single(x => x.FileModel.Id == id);
	}
}