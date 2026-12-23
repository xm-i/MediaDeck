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
		vm.DisplayTime.IsCompletedOrDisposed.ShouldBeFalse();

		vm.Dispose();

		vm.DisposeState.ShouldBe(DisposeState.Disposed);
		vm.ThumbnailFilePath.IsCompletedOrDisposed.ShouldBeTrue();
		vm.LargeThumbnailFilePath.IsCompletedOrDisposed.ShouldBeTrue();
		vm.DisplayTime.IsCompletedOrDisposed.ShouldBeTrue();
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
	/// 撮影日時が設定されている場合、<c>DisplayTime</c> は撮影日時を優先し、
	/// <c>CreationTime</c> はファイルの作成日時を維持することを検証します。
	/// </summary>
	[Fact]
	public void Initialize_WhenTakenTimeIsSet_DisplayTimePrefersTakenTime() {
		var creationTime = new DateTime(2026, 2, 3, 4, 5, 6);
		var takenTime = new DateTime(2024, 5, 1, 12, 34, 56);
		var model = new TestFileModel {
			Id = 5,
			MediaType = MediaType.Image,
			FilePath = Path.Combine(Path.GetTempPath(), "images", "photo.jpg"),
			CreationTime = creationTime,
			TakenTime = takenTime,
			Exists = true
		};

		using var vm = new TestMediaItemViewModel(MediaType.Image);
		vm.Initialize(model);

		vm.DisplayTime.Value.ShouldBe(takenTime);
		vm.CreationTime.Value.ShouldBe(creationTime);
	}

	/// <summary>
	/// 撮影日時が <c>null</c> または既定値（<see cref="DateTime.MinValue"/>）の場合、
	/// <c>DisplayTime</c> はファイルの作成日時にフォールバックすることを検証します。
	/// </summary>
	[Fact]
	public void Initialize_WhenTakenTimeIsNullOrDefault_DisplayTimeFallsBackToCreationTime() {
		var creationTime = new DateTime(2026, 2, 3, 4, 5, 6);
		var nullModel = new TestFileModel {
			Id = 6,
			MediaType = MediaType.Image,
			FilePath = Path.Combine(Path.GetTempPath(), "images", "no-taken.jpg"),
			CreationTime = creationTime,
			TakenTime = null,
			Exists = true
		};
		var defaultModel = new TestFileModel {
			Id = 7,
			MediaType = MediaType.Image,
			FilePath = Path.Combine(Path.GetTempPath(), "images", "default-taken.jpg"),
			CreationTime = creationTime,
			TakenTime = default(DateTime),
			Exists = true
		};

		using var nullVm = new TestMediaItemViewModel(MediaType.Image);
		nullVm.Initialize(nullModel);
		using var defaultVm = new TestMediaItemViewModel(MediaType.Image);
		defaultVm.Initialize(defaultModel);

		nullVm.DisplayTime.Value.ShouldBe(creationTime);
		defaultVm.DisplayTime.Value.ShouldBe(creationTime);
	}

	/// <summary>
	/// モデルの変更通知時に、撮影日時の設定・解除および作成日時の変更へ
	/// <c>DisplayTime</c> が正しく追従することを検証します。
	/// </summary>
	[Fact]
	public void OnModelChanged_UpdatesDisplayTimeAccordingToTakenAndCreationTime() {
		using var sp = CreateScopedProvider();
		var op = new Mock<IMediaItemOperator>().Object;
		var provider = new Mock<IMediaItemTypeProvider>().Object;
		var initialCreationTime = new DateTime(2026, 1, 10, 9, 0, 0);
		var updatedCreationTime = new DateTime(2026, 3, 20, 15, 30, 0);
		var takenTime = new DateTime(2024, 8, 14, 18, 45, 0);
		var model = new TestMediaItemModel(op, MediaType.Image, provider, sp);
		model.Initialize(11, Path.Combine(Path.GetTempPath(), "images", "sync.jpg"));
		model.CreationTime = initialCreationTime;
		model.TakenTime = null;
		model.Exists = true;

		using var vm = new TestMediaItemViewModel(MediaType.Image);
		vm.Initialize(model);
		vm.DisplayTime.Value.ShouldBe(initialCreationTime);

		model.TakenTime = takenTime;
		model.NotifyChanged();
		vm.DisplayTime.Value.ShouldBe(takenTime);
		vm.CreationTime.Value.ShouldBe(initialCreationTime);

		model.TakenTime = null;
		model.NotifyChanged();
		vm.DisplayTime.Value.ShouldBe(initialCreationTime);

		model.CreationTime = updatedCreationTime;
		model.NotifyChanged();
		vm.CreationTime.Value.ShouldBe(updatedCreationTime);
		vm.DisplayTime.Value.ShouldBe(updatedCreationTime);
	}
}