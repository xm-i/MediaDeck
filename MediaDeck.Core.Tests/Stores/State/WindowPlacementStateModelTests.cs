using MediaDeck.Composition.Stores.State.Model;
using Shouldly;

namespace MediaDeck.Core.Tests.Stores.State;

/// <summary>
/// <see cref="WindowPlacementStateModel"/> のユニットテストクラスです。
/// </summary>
public class WindowPlacementStateModelTests {
	/// <summary>
	/// 拡大率と一緒に保存した大きさは必ず復元し、拡大率のない古い大きさは、今の初期サイズ（1000×700）以上のときだけ復元することを検証します（#403）。
	/// </summary>
	/// <param name="width">保存されている幅</param>
	/// <param name="height">保存されている高さ</param>
	/// <param name="scale">保存されている拡大率（0 は保存されていない）</param>
	/// <param name="expected">復元してよいかどうか</param>
	[Theory]
	[InlineData(600, 400, 1.0, true)]
	[InlineData(1497, 1088, 0d, true)]
	[InlineData(1000, 700, 0d, true)]
	[InlineData(999, 1088, 0d, false)]
	[InlineData(1497, 699, 0d, false)]
	[InlineData(0, 0, 0d, false)]
	[InlineData(0, 0, 1.0, false)]
	public void CanRestoreSubWindowSize_ChecksOldSizeWithoutScale(int width, int height, double scale, bool expected) {
		var placement = new WindowPlacementStateModel { Width = width, Height = height, Scale = scale };

		placement.CanRestoreSubWindowSize(1000, 700).ShouldBe(expected);
	}
}