using MediaDeck.Composition.Interfaces.MediaItemTypes;
using MediaDeck.Composition.Interfaces.MediaItemTypes.ViewModels;
using MediaDeck.Composition.Objects;
using MediaDeck.ViewModels.Thumbnails;
using Moq;
using R3;
using Shouldly;

namespace MediaDeck.Core.Tests.ViewModels;

/// <summary>
/// <see cref="ThumbnailPickerSelectorViewModel"/> が、選んだ一覧の枠の大きさをサムネイルピッカーへ伝えることを検証する単体テスト。
/// </summary>
public sealed class ThumbnailPickerSelectorViewModelTests {
	/// <summary>
	/// 枠の大きさを、開いたファイルのピッカーへ渡すことと、ウィンドウを開いたまま同じファイルを選び直したときも、表示中のピッカーへ渡すことを検証します。
	/// </summary>
	[Fact]
	public void DisplayArea_IsPassedToCurrentPicker() {
		using var hasError = new BindableReactiveProperty<bool>(false);
		var picker = new Mock<IThumbnailPickerViewModel>();
		picker.SetupProperty(x => x.DisplayArea);
		picker.SetupGet(x => x.HasError).Returns(hasError);
		picker.Setup(x => x.LoadAsync(It.IsAny<IMediaItemViewModel>())).Returns(Task.CompletedTask);
		var item = new Mock<IMediaItemViewModel>();
		item.SetupGet(x => x.FilePath).Returns(Path.Combine("photos", "1.jpg"));
		var service = new Mock<IMediaItemTypeService>();
		service.Setup(x => x.CreateThumbnailPickerViewModel(item.Object)).Returns(picker.Object);
		using var vm = new ThumbnailPickerSelectorViewModel(service.Object);

		vm.DisplayArea = new ThumbnailDisplayArea(240, 200, 1);
		vm.FileViewModel.Value = item.Object;

		vm.ThumbnailPickerViewModel.Value.ShouldBe(picker.Object);
		picker.Object.DisplayArea.ShouldBe(new ThumbnailDisplayArea(240, 200, 1));

		vm.DisplayArea = new ThumbnailDisplayArea(56, 56, 1.5);
		vm.FileViewModel.Value = item.Object;

		picker.Object.DisplayArea.ShouldBe(new ThumbnailDisplayArea(56, 56, 1.5));
	}
}