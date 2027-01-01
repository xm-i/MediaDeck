using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces.MediaItemTypes.ViewModels;
using MediaDeck.Composition.Stores.State.Model;
using MediaDeck.Composition.Tables;
using MediaDeck.ViewModels.Panes.ViewerPanes;
using Shouldly;

namespace MediaDeck.Core.Tests.ViewModels.Panes.ViewerPanes;

/// <summary>
/// PDF・アーカイブを最後まで見たあとに開く次のファイルを決める、<see cref="MediaPreviewViewModel"/> の結合テスト。
/// </summary>
public sealed class MediaPreviewNextPagedFileTests {
	/// <summary>
	/// 一覧の並びで次の PDF・アーカイブへ移り、ほかの種類・なくなったファイル・読み込めなかったファイルを飛ばし、最後からは移らないことを検証します。
	/// </summary>
	[Fact]
	public void MoveToNextPagedFile_MovesInListOrderAndStopsAtEnd() {
		using var env = CreateEnvironment(
			ViewerType.Wrap,
			Item(1, MediaType.Pdf),
			Item(2, MediaType.Archive),
			Item(3, MediaType.Image),
			Item(4, MediaType.Video),
			Item(5, MediaType.Archive, x => x.IsExists = false),
			Item(6, MediaType.Pdf, x => x.HealthStatus = FileHealthStatus.ReadError),
			Item(7, MediaType.Pdf),
			Item(8, MediaType.Image));
		var preview = Open(env, 2);

		preview.GetNextPagedFile()!.FileModel.Id.ShouldBe(7);
		preview.SelectedFile.Value!.FileModel.Id.ShouldBe(2, "調べるだけでは移らない");

		preview.MoveToNextPagedFile().ShouldBeTrue();
		preview.SelectedFile.Value!.FileModel.Id.ShouldBe(7);
		env.SelectedFiles.Select(x => x.FileModel.Id).ShouldBe([7]);

		preview.GetNextPagedFile().ShouldBeNull("先頭の PDF へは戻らない");
		preview.MoveToNextPagedFile().ShouldBeFalse();
		preview.SelectedFile.Value!.FileModel.Id.ShouldBe(7);
	}

	/// <summary>
	/// 詳細ビューアでも、次の PDF・アーカイブへ移ることを検証します。
	/// </summary>
	[Fact]
	public void MoveToNextPagedFile_InDetailViewer_Moves() {
		using var env = CreateEnvironment(ViewerType.Detail, Item(1, MediaType.Archive), Item(2, MediaType.Image), Item(3, MediaType.Pdf));
		var preview = env.ViewerSelector.DetailViewerViewModel.Preview;
		GetLibrary(env).SelectSingleFile(GetFile(env, 1));

		preview.MoveToNextPagedFile().ShouldBeTrue();

		preview.SelectedFile.Value!.FileModel.Id.ShouldBe(3);
	}

	/// <summary>
	/// 一覧にないファイル（閲覧履歴から開いたものなど）では、次がないことを検証します。
	/// </summary>
	[Fact]
	public void GetNextPagedFile_FileOutsideList_ReturnsNull() {
		using var env = CreateEnvironment(ViewerType.Wrap, Item(1, MediaType.Pdf), Item(2, MediaType.Pdf), Item(3, MediaType.Pdf));
		var library = GetLibrary(env);
		var model = GetFile(env, 1).FileModel;
		env.Library.Files.Remove(model);
		env.WaitUntil(() => library.Files.Count == 2);
		var viewer = env.ViewerSelector.InternalViewer;
		viewer.Open(model);
		env.WaitUntil(() => viewer.Preview.SelectedFile.Value is not null);

		viewer.Preview.GetNextPagedFile().ShouldBeNull();
		viewer.Preview.MoveToNextPagedFile().ShouldBeFalse();

		viewer.Preview.SelectedFile.Value!.FileModel.Id.ShouldBe(1);
	}

	/// <summary>
	/// 何も表示していないときは、次がないことを検証します。
	/// </summary>
	[Fact]
	public void GetNextPagedFile_NothingShown_ReturnsNull() {
		using var env = CreateEnvironment(ViewerType.Wrap, Item(1, MediaType.Pdf));

		env.ViewerSelector.InternalViewer.Preview.GetNextPagedFile().ShouldBeNull();
	}

	/// <summary>
	/// 指定した種類のレコードを作ります。
	/// </summary>
	/// <param name="id">ID。</param>
	/// <param name="mediaType">種類。</param>
	/// <param name="configure">追加の設定。</param>
	/// <returns>レコード。</returns>
	private static MediaItem Item(long id, MediaType mediaType, Action<MediaItem>? configure = null) {
		return TestMediaItems.Create(id, mediaType: mediaType, configure: configure);
	}

	/// <summary>
	/// 指定したファイルを内部ビューアで開きます。
	/// </summary>
	/// <param name="env">テスト環境。</param>
	/// <param name="id">ファイルの ID。</param>
	/// <returns>内部ビューアのプレビュー。</returns>
	private static MediaPreviewViewModel Open(ViewerTestEnvironment env, long id) {
		env.ViewerSelector.InternalViewer.Open(GetFile(env, id).FileModel);
		return env.ViewerSelector.InternalViewer.Preview;
	}

	/// <summary>
	/// 指定したビューアを表示し、ファイルを ID の順に読み込んだ環境を作ります。
	/// </summary>
	/// <param name="activeViewer">表示するビューア。</param>
	/// <param name="items">登録するファイル。</param>
	/// <returns>テスト環境。</returns>
	private static ViewerTestEnvironment CreateEnvironment(ViewerType activeViewer, params MediaItem[] items) {
		var env = new ViewerTestEnvironment(activeViewer);
		env.SeedItems(items);
		env.ReloadLibrary(items.Length);
		var library = GetLibrary(env);
		env.WaitUntil(() => library.Files.Count == items.Length);
		library.Files.Select(x => x.FileModel.Id).ShouldBe(items.Select(x => x.MediaItemId));
		return env;
	}

	/// <summary>
	/// 画面用の一覧を取得します。
	/// </summary>
	/// <param name="env">テスト環境。</param>
	/// <returns>一覧の ViewModel。</returns>
	private static MediaContentLibraryViewModel GetLibrary(ViewerTestEnvironment env) {
		return env.ViewerSelector.WrapViewerViewModel.MediaContentLibraryViewModel;
	}

	/// <summary>
	/// 一覧から ID でファイルを取得します。
	/// </summary>
	/// <param name="env">テスト環境。</param>
	/// <param name="id">ファイルの ID。</param>
	/// <returns>ファイル。</returns>
	private static IMediaItemViewModel GetFile(ViewerTestEnvironment env, long id) {
		return GetLibrary(env).Files.Single(x => x.FileModel.Id == id);
	}
}