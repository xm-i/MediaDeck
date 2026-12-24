using MediaDeck.MediaItemTypes.Base.Models;
using Shouldly;

namespace MediaDeck.Core.Tests.MediaItemTypes;

/// <summary>
/// 並べた画像の表示位置を扱う <see cref="ImageViewState"/> と <see cref="ImageViewLink{TKey}"/> の単体テスト。
/// </summary>
public sealed class ImageViewLinkTests {
	private const string ImageA = "A";
	private const string ImageB = "B";
	private const double Tolerance = 1e-9;

	/// <summary>
	/// 移動量を割合に変換し、解像度も表示の大きさも違う画像の移動量へ戻すと、同じ部分が中央に来ることを検証します。
	/// </summary>
	[Fact]
	public void State_ConvertsTranslationBetweenDifferentImageSizes() {
		// 幅 600 の画像を 2 倍にして 150 右へ動かすと、中央には左から 37.5% の位置が映る
		var state = ImageViewState.FromTranslation(2, 150, -80, 600, 400);

		state.CenterX.ShouldBe(0.375, Tolerance);
		state.CenterY.ShouldBe(0.6, Tolerance);

		var (x, y) = state.ToTranslation(300, 200);
		x.ShouldBe(75, Tolerance);
		y.ShouldBe(-40, Tolerance);
	}

	/// <summary>
	/// 画像の大きさがまだ決まっていないときに、割合が不正な値にならず中央になることを検証します。
	/// </summary>
	[Fact]
	public void State_WhenImageSizeIsUnknown_IsCentered() {
		ImageViewState.FromTranslation(3, 10, 20, 0, 0).ShouldBe(new ImageViewState(3, 0.5, 0.5));
	}

	/// <summary>
	/// 連動中に 1 枚を動かすと、ほかの画像も同じ拡大率と位置になることを検証します。
	/// </summary>
	[Fact]
	public void Move_WhenLinked_MovesOtherImages() {
		var link = new ImageViewLink<string>();
		var moved = new ImageViewState(4, 0.3, 0.7);

		link.Move(ImageA, ImageViewState.Fit, moved, isLinked: true);

		link.GetState(ImageA).ShouldBe(moved);
		link.GetState(ImageB).ShouldBe(moved);
	}

	/// <summary>
	/// 連動していないときに 1 枚を動かしても、ほかの画像は動かないことを検証します。
	/// </summary>
	[Fact]
	public void Move_WhenNotLinked_KeepsOtherImages() {
		var link = new ImageViewLink<string>();
		var moved = new ImageViewState(4, 0.3, 0.7);

		link.Move(ImageA, ImageViewState.Fit, moved, isLinked: false);

		ShouldBeClose(link.GetState(ImageA), moved);
		link.GetState(ImageB).ShouldBe(ImageViewState.Fit);
	}

	/// <summary>
	/// 連動をオフにして 1 枚だけ直したあと、オンに戻すと、位置と拡大率のずれを保ったまま連動することを検証します。
	/// </summary>
	[Fact]
	public void Move_AfterAdjustingOneImage_KeepsOffset() {
		var link = new ImageViewLink<string>();
		var shared = new ImageViewState(4, 0.3, 0.5);
		link.Move(ImageA, ImageViewState.Fit, shared, isLinked: true);
		link.Move(ImageB, shared, new ImageViewState(2, 0.4, 0.45), isLinked: false);

		link.Move(ImageA, shared, new ImageViewState(6, 0.5, 0.6), isLinked: true);
		ShouldBeClose(link.GetState(ImageB), new ImageViewState(3, 0.6, 0.55));

		// ずらした側を動かしても、同じずれでもう片方が動く
		link.Move(ImageB, link.GetState(ImageB), new ImageViewState(4, 0.5, 0.45), isLinked: true);
		ShouldBeClose(link.GetState(ImageA), new ImageViewState(8, 0.4, 0.5));
	}

	/// <summary>
	/// 連動をオフにしてオンに戻すだけでは、どの画像の位置も変わらないことを検証します。
	/// </summary>
	[Fact]
	public void Move_WhenImageIsRestoredWhileNotLinked_LeavesNoOffset() {
		var link = new ImageViewLink<string>();
		var shared = new ImageViewState(4, 0.3, 0.5);
		var adjusted = new ImageViewState(5, 0.4, 0.6);
		link.Move(ImageA, ImageViewState.Fit, shared, isLinked: true);
		link.Move(ImageB, shared, adjusted, isLinked: false);

		link.Move(ImageB, adjusted, shared, isLinked: false);

		ShouldBeClose(link.GetState(ImageA), shared);
		ShouldBeClose(link.GetState(ImageB), shared);
	}

	/// <summary>
	/// 連動中に全体表示へ戻すと、すべての画像が全体表示になり、ずれもなくなることを検証します。
	/// </summary>
	[Fact]
	public void Move_WhenLinkedImageReturnsToFit_ClearsOffsets() {
		var link = new ImageViewLink<string>();
		var shared = new ImageViewState(4, 0.3, 0.5);
		link.Move(ImageA, ImageViewState.Fit, shared, isLinked: true);
		link.Move(ImageB, shared, new ImageViewState(2, 0.4, 0.45), isLinked: false);

		link.Move(ImageA, shared, ImageViewState.Fit, isLinked: true);
		link.GetState(ImageB).ShouldBe(ImageViewState.Fit);

		var moved = new ImageViewState(3, 0.2, 0.8);
		link.Move(ImageA, ImageViewState.Fit, moved, isLinked: true);
		link.GetState(ImageB).ShouldBe(moved);
	}

	/// <summary>
	/// 縦横比の違いで横に動かせない画像を縦に動かしても、ほかの画像の横の位置を引き戻さないことを検証します。
	/// </summary>
	[Fact]
	public void Move_WhenAxisDidNotChange_DoesNotPullOtherImagesBack() {
		var link = new ImageViewLink<string>();
		link.Move(ImageA, ImageViewState.Fit, new ImageViewState(2, 0.3, 0.5), isLinked: true);

		// B は縦長で、横は全体が入っているため中央のまま動かせない
		link.Move(ImageB, new ImageViewState(2, 0.5, 0.5), new ImageViewState(2, 0.5, 0.6), isLinked: true);

		ShouldBeClose(link.GetState(ImageA), new ImageViewState(2, 0.3, 0.6));
	}

	/// <summary>
	/// 表示位置が、計算の誤差を除いて同じであることを検証します。
	/// </summary>
	/// <param name="actual">実際の表示位置。</param>
	/// <param name="expected">期待する表示位置。</param>
	private static void ShouldBeClose(ImageViewState actual, ImageViewState expected) {
		actual.ZoomFactor.ShouldBe(expected.ZoomFactor, Tolerance);
		actual.CenterX.ShouldBe(expected.CenterX, Tolerance);
		actual.CenterY.ShouldBe(expected.CenterY, Tolerance);
	}
}