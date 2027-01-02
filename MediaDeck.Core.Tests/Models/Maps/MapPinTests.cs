using System.Drawing;
using MediaDeck.Composition.Interfaces.MediaItemTypes.Models;
using MediaDeck.Composition.Interfaces.Primitives;
using MediaDeck.Core.Models.Maps;
using Moq;
using R3;
using Shouldly;
using Rectangle = MediaDeck.Core.Models.Maps.Rectangle;

namespace MediaDeck.Core.Tests.Models.Maps;

/// <summary>
/// <see cref="MapPin"/> のテストクラス
/// </summary>
public class MapPinTests {
	[Fact]
	public void Constructor_SetsPropertiesCorrectly() {
		// Arrange
		var mockFile = new Mock<IMediaItemModel>();
		var mockLocation = new Mock<ILocation>();
		mockFile.Setup(f => f.Location).Returns(mockLocation.Object);
		var rect = new Rectangle(new Point(10, 20), new Size(30, 40));

		// Act
		var mapPin = new MapPin(mockFile.Object, rect);

		// Assert
		mapPin.Core.Value.ShouldBe(mockFile.Object);
		mapPin.CoreRectangle.ShouldBe(rect);
		mapPin.Location.ShouldBe(mockLocation.Object);
		mapPin.Items.ShouldHaveSingleItem().ShouldBe(mockFile.Object);
		mapPin.Count.Value.ShouldBe(1);
		mapPin.PinState.Value.ShouldBe(PinState.Unselected);
	}

	[Fact]
	public void Items_CountChanged_UpdatesCountProperty() {
		// Arrange
		var mockFile1 = new Mock<IMediaItemModel>();
		var mockFile2 = new Mock<IMediaItemModel>();
		var rect = new Rectangle(new Point(0, 0), new Size(100, 100));
		var mapPin = new MapPin(mockFile1.Object, rect);

		// Act
		mapPin.Items.Add(mockFile2.Object);

		// Assert
		mapPin.Count.Value.ShouldBe(2);
	}

	[Fact]
	public void ToString_ReturnsExpectedFormat() {
		// Arrange
		var mockFile = new Mock<IMediaItemModel>();
		mockFile.Setup(f => f.FilePath).Returns("test/path/to/file.jpg");
		var rect = new Rectangle(new Point(0, 0), new Size(100, 100));
		var mapPin = new MapPin(mockFile.Object, rect);

		// Act
		var result = mapPin.ToString();

		// Assert
		result.ShouldBe("<[MediaDeck.Core.Models.Maps.MapPin] test/path/to/file.jpg>");
	}

	/// <summary>
	/// <see cref="MapPin.ReplaceItems"/> でアイテムを一括置換した際、中間値 0 を挟まず最終件数のみ通知されることを検証します。
	/// </summary>
	[Fact]
	public void ReplaceItems_UpdatesCountWithoutIntermediateZero() {
		// Arrange
		var mockFile1 = new Mock<IMediaItemModel>();
		var mockFile2 = new Mock<IMediaItemModel>();
		var mockFile3 = new Mock<IMediaItemModel>();
		var rect = new Rectangle(new Point(0, 0), new Size(64, 72));
		using var mapPin = new MapPin(mockFile1.Object, rect);
		var observedCounts = new List<int>();
		using var subscription = mapPin.Count.Subscribe(x => observedCounts.Add(x));
		observedCounts.Clear();

		// Act
		mapPin.ReplaceItems([mockFile1.Object, mockFile2.Object, mockFile3.Object, mockFile2.Object]);

		// Assert
		observedCounts.ShouldBe([3]);
		mapPin.Count.Value.ShouldBe(3);
		mapPin.Items.Count.ShouldBe(3);
	}
}