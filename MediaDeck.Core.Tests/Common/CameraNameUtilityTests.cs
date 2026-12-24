using MediaDeck.Common.Utilities;
using Shouldly;

namespace MediaDeck.Core.Tests.Common;

/// <summary>
/// <see cref="CameraNameUtility"/> の単体テスト。
/// </summary>
public class CameraNameUtilityTests {
	/// <summary>
	/// メーカー名と機種名がつながり、機種名にメーカー名が含まれているときは重ならないことを検証します（#399）。
	/// </summary>
	/// <param name="make">メーカー名</param>
	/// <param name="model">機種名</param>
	/// <param name="expected">表示用の文字列</param>
	[Theory]
	[InlineData("Canon", "Canon EOS R8", "Canon EOS R8")]
	[InlineData("NIKON CORPORATION", "NIKON D50", "NIKON D50")]
	[InlineData("Eastman Kodak Company", "KODAK EASYSHARE C743", "KODAK EASYSHARE C743")]
	[InlineData("samsung", "Samsung Galaxy", "Samsung Galaxy")]
	[InlineData("LG", "LG-H870", "LG-H870")]
	[InlineData("SONY", "ILCE-7M3", "SONY ILCE-7M3")]
	[InlineData("Apple", "iPhone 15", "Apple iPhone 15")]
	[InlineData("Leica", "LeicaX", "Leica LeicaX")]
	[InlineData("Canon ", " Canon EOS R8 ", "Canon EOS R8")]
	[InlineData("Canon", null, "Canon")]
	[InlineData("Canon", " ", "Canon")]
	[InlineData(null, "EOS R8", "EOS R8")]
	[InlineData(null, null, "")]
	[InlineData("---", "---", "--- ---")]
	public void ToDisplayText_DoesNotRepeatMakeName(string? make, string? model, string expected) {
		CameraNameUtility.ToDisplayText(make, model).ShouldBe(expected);
	}
}