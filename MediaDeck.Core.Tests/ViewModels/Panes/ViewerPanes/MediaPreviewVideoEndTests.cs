using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces.MediaItemTypes.ViewModels;
using MediaDeck.Composition.Stores.Config.Model;
using MediaDeck.Composition.Stores.State.Model;
using MediaDeck.Composition.Tables;
using MediaDeck.ViewModels.Panes.ViewerPanes;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace MediaDeck.Core.Tests.ViewModels.Panes.ViewerPanes;

/// <summary>
/// 動画の再生が終わったあとの動きを決める、<see cref="MediaPreviewViewModel"/> の結合テスト。
/// </summary>
public sealed class MediaPreviewVideoEndTests {
	/// <summary>
	/// 「検索結果をループ」以外では、ビューアが行うことだけを返し、表示中の動画は変えないことを検証します。定義にない番号は「何もしない」と同じです。
	/// </summary>
	/// <param name="action">設定。</param>
	/// <param name="expected">ビューアが行うこと。</param>
	[Theory]
	[InlineData(VideoEndAction.None, VideoEndStep.None)]
	[InlineData(VideoEndAction.Close, VideoEndStep.Close)]
	[InlineData(VideoEndAction.LoopFile, VideoEndStep.None)]
	[InlineData((VideoEndAction)99, VideoEndStep.None)]
	public void HandleVideoEnded_ActionWithoutMoving_KeepsFile(VideoEndAction action, VideoEndStep expected) {
		using var env = CreateEnvironment(action, Video(1), Video(2));
		var preview = Open(env, 1);

		End(preview).ShouldBe(expected);

		preview.SelectedFile.Value!.FileModel.Id.ShouldBe(1);
	}

	/// <summary>
	/// 一覧の並びで次の動画へ移り、最後の次は先頭に戻ることと、動画以外・なくなったファイル・読み込めなかったファイルを飛ばすことを検証します。
	/// </summary>
	[Fact]
	public void HandleVideoEnded_LoopSearchResults_PlaysPlayableVideosInOrder() {
		using var env = CreateEnvironment(
			VideoEndAction.LoopSearchResults,
			TestMediaItems.Create(1),
			Video(2),
			TestMediaItems.Create(3, mediaType: MediaType.Archive),
			Video(4, x => x.IsExists = false),
			Video(5, x => x.HealthStatus = FileHealthStatus.ReadError),
			Video(6),
			Video(7));
		var preview = Open(env, 2);

		var ids = Enumerable.Range(0, 4).Select(_ => {
			End(preview).ShouldBe(VideoEndStep.Play);
			return preview.SelectedFile.Value!.FileModel.Id;
		}).ToArray();

		ids.ShouldBe([6, 7, 2, 6]);
		env.SelectedFiles.Select(x => x.FileModel.Id).ShouldBe([6]);
	}

	/// <summary>
	/// 詳細ビューアでも、次の動画へ移ることを検証します。
	/// </summary>
	[Fact]
	public void HandleVideoEnded_InDetailViewer_PlaysNextVideo() {
		using var env = CreateEnvironment(ViewerType.Detail, VideoEndAction.LoopSearchResults, Video(1), Video(2));
		var preview = env.ViewerSelector.DetailViewerViewModel.Preview;
		GetLibrary(env).SelectSingleFile(GetFile(env, 1));

		End(preview).ShouldBe(VideoEndStep.Play);

		preview.SelectedFile.Value!.FileModel.Id.ShouldBe(2);
	}

	/// <summary>
	/// 動画が 1 本だけなら、同じ動画をもう一度再生することを検証します。
	/// </summary>
	[Fact]
	public void HandleVideoEnded_OnlyOneVideo_PlaysItAgain() {
		using var env = CreateEnvironment(VideoEndAction.LoopSearchResults, TestMediaItems.Create(1), Video(2), TestMediaItems.Create(3));
		var preview = Open(env, 2);

		End(preview).ShouldBe(VideoEndStep.Play);

		preview.SelectedFile.Value!.FileModel.Id.ShouldBe(2);
	}

	/// <summary>
	/// 一覧にない動画（閲覧履歴から開いたものなど）では、次がないため移らないことを検証します。
	/// </summary>
	[Fact]
	public void HandleVideoEnded_FileOutsideList_DoesNothing() {
		using var env = CreateEnvironment(VideoEndAction.LoopSearchResults, Video(1), Video(2), Video(3));
		var library = GetLibrary(env);
		var model = GetFile(env, 3).FileModel;
		env.Library.Files.Remove(model);
		env.WaitUntil(() => library.Files.Count == 2);
		var viewer = env.ViewerSelector.InternalViewer;
		viewer.Open(model);
		env.WaitUntil(() => viewer.Preview.SelectedFile.Value is not null);

		End(viewer.Preview).ShouldBe(VideoEndStep.None);

		viewer.Preview.SelectedFile.Value!.FileModel.Id.ShouldBe(3);
	}

	/// <summary>
	/// スライドショー中は、スライドショーの送りを優先して何もしないことを検証します。
	/// </summary>
	/// <param name="action">設定。</param>
	[Theory]
	[InlineData(VideoEndAction.Close)]
	[InlineData(VideoEndAction.LoopSearchResults)]
	public void HandleVideoEnded_DuringSlideshow_DoesNothing(VideoEndAction action) {
		using var env = CreateEnvironment(action, Video(1), Video(2));
		var preview = Open(env, 1);
		preview.Slideshow.Start();

		End(preview).ShouldBe(VideoEndStep.None);

		preview.SelectedFile.Value!.FileModel.Id.ShouldBe(1);
	}

	/// <summary>
	/// 終わったことが届く前に別のファイルへ移った場合と、ビューアを閉じた場合は、何もしないことを検証します。
	/// </summary>
	/// <param name="action">設定。</param>
	[Theory]
	[InlineData(VideoEndAction.Close)]
	[InlineData(VideoEndAction.LoopSearchResults)]
	public void HandleVideoEnded_AfterLeavingVideo_DoesNothing(VideoEndAction action) {
		using var env = CreateEnvironment(action, Video(1), Video(2), Video(3));
		var preview = Open(env, 1);
		var ended = preview.SelectedFile.Value!;

		preview.MoveSelection(1);
		preview.HandleVideoEnded(ended).ShouldBe(VideoEndStep.None);
		preview.SelectedFile.Value!.FileModel.Id.ShouldBe(2);

		ended = preview.SelectedFile.Value!;
		env.ViewerSelector.InternalViewer.CloseViewer();
		preview.HandleVideoEnded(ended).ShouldBe(VideoEndStep.None);
		GetLibrary(env).SelectedFile.Value.ShouldBeSameAs(ended);
	}

	/// <summary>
	/// 自動で移った動画を開けないときは次の動画へ進み、続けて決まった本数を開けなければ止めることを検証します。
	/// </summary>
	[Fact]
	public void HandleVideoOpenFailed_AutoPlayed_SkipsUntilLimit() {
		using var env = CreateEnvironment(VideoEndAction.LoopSearchResults, [.. Enumerable.Range(1, 10).Select(x => Video(x))]);
		var preview = Open(env, 1);
		End(preview).ShouldBe(VideoEndStep.Play);

		for (var i = 1; i < MediaPreviewViewModel.MaxConsecutiveOpenFailures; i++) {
			Fail(preview).ShouldBe(VideoEndStep.Play);
			preview.SelectedFile.Value!.FileModel.Id.ShouldBe(2 + i);
		}
		// 途中で 1 本でも最後まで再生できたら、数え直す
		End(preview).ShouldBe(VideoEndStep.Play);
		for (var i = 1; i < MediaPreviewViewModel.MaxConsecutiveOpenFailures; i++) {
			Fail(preview).ShouldBe(VideoEndStep.Play);
		}
		var last = preview.SelectedFile.Value;

		Fail(preview).ShouldBe(VideoEndStep.None);
		Fail(preview).ShouldBe(VideoEndStep.None, "止めたあとに同じ動画を開き直して失敗しても、進まない");

		preview.SelectedFile.Value.ShouldBeSameAs(last);
	}

	/// <summary>
	/// 利用者が選んだ動画を開けないときは、次の動画へ進まないことを検証します。自動で移った動画から離れて戻った場合も同じです。
	/// </summary>
	[Fact]
	public void HandleVideoOpenFailed_SelectedByUser_DoesNothing() {
		using var env = CreateEnvironment(VideoEndAction.LoopSearchResults, Video(1), Video(2), Video(3));
		var preview = Open(env, 1);
		Fail(preview).ShouldBe(VideoEndStep.None);

		End(preview).ShouldBe(VideoEndStep.Play);
		preview.MoveSelection(1);
		preview.MoveSelection(-1);
		Fail(preview).ShouldBe(VideoEndStep.None);

		preview.SelectedFile.Value!.FileModel.Id.ShouldBe(2);
	}

	/// <summary>
	/// 自動で移った動画を開いている間に設定を変えたら、開けなくても次の動画へ進まないことを検証します。
	/// </summary>
	[Fact]
	public void HandleVideoOpenFailed_AfterSettingChanged_DoesNothing() {
		using var env = CreateEnvironment(VideoEndAction.LoopSearchResults, Video(1), Video(2), Video(3));
		var preview = Open(env, 1);
		End(preview).ShouldBe(VideoEndStep.Play);

		GetUiConfig(env).VideoEndAction.Value = VideoEndAction.None;

		Fail(preview).ShouldBe(VideoEndStep.None);
		preview.SelectedFile.Value!.FileModel.Id.ShouldBe(2);
	}

	/// <summary>
	/// 表示中の動画の再生が終わったことを知らせます。
	/// </summary>
	/// <param name="preview">プレビュー。</param>
	/// <returns>ビューアが行うこと。</returns>
	private static VideoEndStep End(MediaPreviewViewModel preview) {
		return preview.HandleVideoEnded(preview.SelectedFile.Value!);
	}

	/// <summary>
	/// 表示中の動画を開けなかったことを知らせます。
	/// </summary>
	/// <param name="preview">プレビュー。</param>
	/// <returns>ビューアが行うこと。</returns>
	private static VideoEndStep Fail(MediaPreviewViewModel preview) {
		return preview.HandleVideoOpenFailed(preview.SelectedFile.Value!);
	}

	/// <summary>
	/// 動画のレコードを作ります。
	/// </summary>
	/// <param name="id">ID。</param>
	/// <param name="configure">追加の設定。</param>
	/// <returns>レコード。</returns>
	private static MediaItem Video(long id, Action<MediaItem>? configure = null) {
		return TestMediaItems.Create(id, $"/media/{id}.mp4", MediaType.Video, configure);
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
	/// グリッドを表示し、ファイルを ID の順に読み込んだ環境を作ります。
	/// </summary>
	/// <param name="action">設定。</param>
	/// <param name="items">登録するファイル。</param>
	/// <returns>テスト環境。</returns>
	private static ViewerTestEnvironment CreateEnvironment(VideoEndAction action, params MediaItem[] items) {
		return CreateEnvironment(ViewerType.Wrap, action, items);
	}

	/// <summary>
	/// 指定したビューアを表示し、ファイルを ID の順に読み込んだ環境を作ります。
	/// </summary>
	/// <param name="activeViewer">表示するビューア。</param>
	/// <param name="action">設定。</param>
	/// <param name="items">登録するファイル。</param>
	/// <returns>テスト環境。</returns>
	private static ViewerTestEnvironment CreateEnvironment(ViewerType activeViewer, VideoEndAction action, params MediaItem[] items) {
		var env = new ViewerTestEnvironment(activeViewer);
		GetUiConfig(env).VideoEndAction.Value = action;
		env.SeedItems(items);
		env.ReloadLibrary(items.Length);
		var library = GetLibrary(env);
		env.WaitUntil(() => library.Files.Count == items.Length);
		library.Files.Select(x => x.FileModel.Id).ShouldBe(items.Select(x => x.MediaItemId));
		return env;
	}

	/// <summary>
	/// UI 設定を取得します。
	/// </summary>
	/// <param name="env">テスト環境。</param>
	/// <returns>UI 設定。</returns>
	private static UiConfigModel GetUiConfig(ViewerTestEnvironment env) {
		return env.RootProvider.GetRequiredService<UiConfigModel>();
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