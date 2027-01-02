using MediaDeck.Common.Base;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces.MediaItemTypes;
using MediaDeck.Composition.Interfaces.MediaItemTypes.Models;
using MediaDeck.Core.Tests.Models.Files.Sort;
using MediaDeck.MediaItemTypes.Base.Models;
using MediaDeck.MediaItemTypes.Base.ViewModels;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using Shouldly;

namespace MediaDeck.Core.Tests.MediaItemTypes;

/// <summary>
/// <see cref="BaseMediaItemViewModel"/> の URI 解決と <see cref="BaseMediaItemViewModel.RefreshThumbnail"/> 動作を検証する単体テスト。
/// </summary>
public sealed class BaseMediaItemViewModelTests {
	private sealed class TestMediaItemViewModel(MediaType mediaType) : BaseMediaItemViewModel(mediaType);

	private sealed class TestMediaItemModel(IMediaItemOperator fileOperator, MediaType mediaType, IMediaItemTypeProvider provider, IServiceProvider sp)
		: BaseMediaItemModel(fileOperator, mediaType, provider, sp);

	private static ServiceProvider CreateScopedProvider() {
		var services = new ServiceCollection();
		services.AddSingleton<MediaDeck.Composition.Interfaces.IStringProvider, StubStringProvider>();
		return services.BuildServiceProvider();
	}

	/// <summary>
	/// 画像アイテムは存在時に元ファイルの安全にエスケープされた URI を <c>LargeThumbnailFilePath</c> / <c>BestThumbnailFilePath</c> とし、
	/// 非存在時は <c>LargeThumbnailFilePath</c> が <c>null</c> になることを検証します。
	/// </summary>
	[Fact]
	public void Initialize_ForImage_ResolvesOriginalFileUriSafely() {
		using var sp = CreateScopedProvider();
		var model = new TestFileModel {
			Id = 1,
			MediaType = MediaType.Image,
			FilePath = @"C:\images\photo #1 100%.jpg",
			ThumbnailFilePath = @"C:\thumbs\300\ab\cdef.jpg",
			Exists = true
		};

		using var vm = new TestMediaItemViewModel(MediaType.Image);
		vm.Initialize(model);

		vm.ThumbnailFilePath.Value.ShouldBe("file:///C:/thumbs/300/ab/cdef.jpg");
		vm.LargeThumbnailFilePath.Value.ShouldBe("file:///C:/images/photo%20%231%20100%25.jpg");
		vm.BestThumbnailFilePath.Value.ShouldBe("file:///C:/images/photo%20%231%20100%25.jpg");

		var missingModel = new TestFileModel {
			Id = 2,
			MediaType = MediaType.Image,
			FilePath = @"C:\images\missing.jpg",
			ThumbnailFilePath = @"C:\thumbs\300\ab\cdef.jpg",
			Exists = false
		};

		using var missingVm = new TestMediaItemViewModel(MediaType.Image);
		missingVm.Initialize(missingModel);

		missingVm.LargeThumbnailFilePath.Value.ShouldBeNull();
		missingVm.BestThumbnailFilePath.Value.ShouldBe("file:///C:/thumbs/300/ab/cdef.jpg");
	}

	/// <summary>
	/// クラウドのみの画像では、表示するだけでダウンロードが始まらないよう元のファイルを使わず、サムネイルを表示することを検証します。
	/// </summary>
	[Fact]
	public void Initialize_ForCloudOnlyImage_DoesNotUseOriginalFile() {
		var model = new TestFileModel {
			Id = 5,
			MediaType = MediaType.Image,
			FilePath = @"C:\images\cloud.jpg",
			ThumbnailFilePath = @"C:\thumbs\300\ab\cdef.jpg",
			Exists = true,
			IsCloudOnly = true
		};

		using var vm = new TestMediaItemViewModel(MediaType.Image);
		vm.Initialize(model);

		vm.LargeThumbnailFilePath.Value.ShouldBeNull();
		vm.BestThumbnailFilePath.Value.ShouldBe("file:///C:/thumbs/300/ab/cdef.jpg");
	}

	/// <summary>
	/// クラウドのみの印は、見つかっているファイルにだけ付き、サムネイルもエラーもないときは大きく表示することを検証します。
	/// </summary>
	/// <param name="exists">ファイルが見つかっているかどうか。</param>
	/// <param name="isCloudOnly">中身がクラウドにしかないかどうか。</param>
	/// <param name="hasThumbnail">サムネイルがあるかどうか。</param>
	/// <param name="healthStatus">読み取り状態。</param>
	/// <param name="isMarkVisible">印を付けるかどうか。</param>
	/// <param name="isPlaceholderVisible">大きく表示するかどうか。</param>
	[Theory]
	[InlineData(true, true, false, FileHealthStatus.NotRead, true, true)]
	[InlineData(true, true, true, FileHealthStatus.Normal, true, false)]
	[InlineData(true, true, false, FileHealthStatus.ReadError, true, false)]
	[InlineData(true, false, false, FileHealthStatus.NotRead, false, false)]
	[InlineData(false, true, false, FileHealthStatus.NotRead, false, false)]
	public void CloudOnlyMark_FollowsModel(bool exists, bool isCloudOnly, bool hasThumbnail, FileHealthStatus healthStatus, bool isMarkVisible, bool isPlaceholderVisible) {
		using var sp = CreateScopedProvider();
		var model = new TestMediaItemModel(new Mock<IMediaItemOperator>().Object, MediaType.Image, new Mock<IMediaItemTypeProvider>().Object, sp);
		model.Initialize(6, @"C:\images\cloud.jpg");
		using var vm = new TestMediaItemViewModel(MediaType.Image);
		vm.Initialize(model);
		vm.IsCloudOnlyMarkVisible.Value.ShouldBeFalse();

		// 表示したあとに変わった場合も、合わせて変わる
		model.Exists = exists;
		model.IsCloudOnly = isCloudOnly;
		model.HealthStatus = healthStatus;
		model.ThumbnailFilePath = hasThumbnail ? @"C:\thumbs\300\ab\cdef.jpg" : null;
		model.NotifyChanged();

		(vm.IsCloudOnlyMarkVisible.Value, vm.IsCloudOnlyPlaceholderVisible.Value).ShouldBe((isMarkVisible, isPlaceholderVisible));
	}

	/// <summary>
	/// サムネイルがない場合、まだ読み込んでいないファイルとクラウドのみのファイルには、作成の失敗を示す画像を使わないことを検証します。
	/// </summary>
	/// <param name="isCloudOnly">中身がクラウドにしかないかどうか。</param>
	/// <param name="healthStatus">読み取り状態。</param>
	/// <param name="isNotReadImage">まだ読み込んでいないことを示す画像を使うかどうか。</param>
	[Theory]
	[InlineData(true, FileHealthStatus.NotRead, true)]
	[InlineData(false, FileHealthStatus.NotRead, true)]
	[InlineData(true, FileHealthStatus.Normal, true)]
	[InlineData(true, FileHealthStatus.ReadError, false)]
	[InlineData(false, FileHealthStatus.Normal, false)]
	public void ThumbnailFilePath_WithoutThumbnail_UsesSubstituteForState(bool isCloudOnly, FileHealthStatus healthStatus, bool isNotReadImage) {
		var model = new TestFileModel { Id = 7, MediaType = MediaType.Video, FilePath = @"C:\videos\cloud.mp4", Exists = true, IsCloudOnly = isCloudOnly, HealthStatus = healthStatus };
		using var vm = new TestMediaItemViewModel(MediaType.Video);
		vm.Initialize(model);
		var expected = isNotReadImage ? "thumbnail_not_read.png" : "thumbnail_creation_failed.png";

		vm.ThumbnailFilePath.Value.ShouldEndWith(expected);
		vm.RefreshThumbnail();
		vm.ThumbnailFilePath.Value.ShouldContain(expected);
	}

	/// <summary>
	/// 画像以外のアイテムで <c>RefreshThumbnail</c> を呼ぶと、小・大・最良すべての URI が新しいタイムスタンプ付きで更新され、
	/// 大きいサムネイル解除時には <c>BestThumbnailFilePath</c> が小サムネイルへ戻ることを検証します。
	/// </summary>
	[Fact]
	public void RefreshThumbnail_ForVideo_UpdatesSmallLargeAndBestUris() {
		using var sp = CreateScopedProvider();
		var op = new Mock<IMediaItemOperator>().Object;
		var provider = new Mock<IMediaItemTypeProvider>().Object;
		var model = new TestMediaItemModel(op, MediaType.Video, provider, sp);
		model.Initialize(10, @"C:\videos\clip.mp4");
		model.ThumbnailFilePath = @"C:\thumbs\300\ab\cdef.jpg";
		model.LargeThumbnailFilePath = @"C:\thumbs\large\1920\ab\cdef.jpg";
		model.Exists = true;

		using var vm = new TestMediaItemViewModel(MediaType.Video);
		vm.Initialize(model);

		vm.LargeThumbnailFilePath.Value.ShouldBe("file:///C:/thumbs/large/1920/ab/cdef.jpg");
		vm.BestThumbnailFilePath.Value.ShouldBe("file:///C:/thumbs/large/1920/ab/cdef.jpg");

		model.LargeThumbnailFilePath = null;
		vm.RefreshThumbnail();

		vm.ThumbnailFilePath.Value.ShouldStartWith("file:///C:/thumbs/300/ab/cdef.jpg?refresh=");
		vm.LargeThumbnailFilePath.Value.ShouldBeNull();
		vm.BestThumbnailFilePath.Value.ShouldBe(vm.ThumbnailFilePath.Value);
	}

	/// <summary>
	/// <c>Dispose</c> 後に <c>DisposeState</c> およびサムネイル URI プロパティの <c>IsCompletedOrDisposed</c> が
	/// 破棄済みとして判定可能になることを検証します。
	/// </summary>
	[Fact]
	public void Dispose_MarksViewModelAndThumbnailPropertiesAsDisposed() {
		using var sp = CreateScopedProvider();
		var model = new TestFileModel {
			Id = 3,
			MediaType = MediaType.Video,
			FilePath = @"C:\videos\clip.mp4",
			ThumbnailFilePath = @"C:\thumbs\300\ab\cdef.jpg",
			LargeThumbnailFilePath = @"C:\thumbs\large\1920\ab\cdef.jpg",
			Exists = true
		};

		var vm = new TestMediaItemViewModel(MediaType.Video);
		vm.Initialize(model);

		vm.ToString().ShouldBe(Path.GetFileName(model.FilePath));
		vm.DisposeState.ShouldBe(DisposeState.NotDisposed);
		vm.ThumbnailFilePath.IsCompletedOrDisposed.ShouldBeFalse();
		vm.LargeThumbnailFilePath.IsCompletedOrDisposed.ShouldBeFalse();
		vm.CreationTime.IsCompletedOrDisposed.ShouldBeFalse();

		vm.Dispose();

		vm.DisposeState.ShouldBe(DisposeState.Disposed);
		vm.ThumbnailFilePath.IsCompletedOrDisposed.ShouldBeTrue();
		vm.LargeThumbnailFilePath.IsCompletedOrDisposed.ShouldBeTrue();
		vm.CreationTime.IsCompletedOrDisposed.ShouldBeTrue();
	}

	/// <summary>
	/// <c>Dispose</c> 後に <see cref="BaseMediaItemViewModel.RefreshThumbnail"/> を呼び出しても
	/// <see cref="ObjectDisposedException"/> をスローしないことを検証します。
	/// </summary>
	[Fact]
	public void RefreshThumbnail_AfterDispose_DoesNotThrow() {
		var model = new TestFileModel {
			Id = 4,
			MediaType = MediaType.Video,
			FilePath = Path.Combine(Path.GetTempPath(), "videos", "clip.mp4"),
			ThumbnailFilePath = Path.Combine(Path.GetTempPath(), "thumbs", "300", "old.jpg"),
			LargeThumbnailFilePath = Path.Combine(Path.GetTempPath(), "thumbs", "large", "1920", "old.jpg"),
			Exists = true
		};

		var vm = new TestMediaItemViewModel(MediaType.Video);
		vm.Initialize(model);
		vm.Dispose();

		model.ThumbnailFilePath = Path.Combine(Path.GetTempPath(), "thumbs", "300", "new.jpg");
		Should.NotThrow(() => vm.RefreshThumbnail());
	}

	/// <summary>
	/// モデルの変更通知時に、<c>CreationTime</c> が作成日時の変更へ追従することを検証します。
	/// </summary>
	[Fact]
	public void OnModelChanged_UpdatesCreationTime() {
		using var sp = CreateScopedProvider();
		var op = new Mock<IMediaItemOperator>().Object;
		var provider = new Mock<IMediaItemTypeProvider>().Object;
		var model = new TestMediaItemModel(op, MediaType.Image, provider, sp);
		model.Initialize(11, Path.Combine(Path.GetTempPath(), "images", "sync.jpg"));
		model.CreationTime = new DateTime(2026, 1, 10, 9, 0, 0);

		using var vm = new TestMediaItemViewModel(MediaType.Image);
		vm.Initialize(model);
		vm.CreationTime.Value.ShouldBe(new DateTime(2026, 1, 10, 9, 0, 0));

		model.CreationTime = new DateTime(2026, 3, 20, 15, 30, 0);
		model.NotifyChanged();
		vm.CreationTime.Value.ShouldBe(new DateTime(2026, 3, 20, 15, 30, 0));
	}
}