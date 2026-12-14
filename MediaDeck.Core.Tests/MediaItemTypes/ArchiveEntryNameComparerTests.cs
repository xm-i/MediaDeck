using MediaDeck.MediaItemTypes.Archive.Models;
using Shouldly;

namespace MediaDeck.Core.Tests.MediaItemTypes;

/// <summary>
/// <see cref="ArchiveEntryNameComparer"/> の単体テスト。
/// </summary>
public sealed class ArchiveEntryNameComparerTests {
	private static string[] Sort(params string[] items) {
		var copy = (string[])items.Clone();
		Array.Sort(copy, ArchiveEntryNameComparer.Instance);
		return copy;
	}

	/// <summary>
	/// 基本的な連番ファイル名が自然順で並ぶことを検証します。
	/// </summary>
	[Fact]
	public void Compare_BasicNumericNames_SortsNaturally() {
		var sorted = Sort("m1.jpg", "m10.jpg", "m2.jpg");

		sorted.ShouldBe(["m1.jpg", "m2.jpg", "m10.jpg"]);
	}

	/// <summary>
	/// 複数の数値ブロックを含むファイル名が各ブロックの数値順で並ぶことを検証します。
	/// </summary>
	[Fact]
	public void Compare_MultipleNumericSegments_SortsNaturally() {
		var sorted = Sort("ch10_p2.jpg", "ch2_p10.jpg", "ch2_p2.jpg", "ch1_p1.jpg");

		sorted.ShouldBe(["ch1_p1.jpg", "ch2_p2.jpg", "ch2_p10.jpg", "ch10_p2.jpg"]);
	}

	/// <summary>
	/// ゼロ埋めが混在する場合でも数値順になり、同数値間では決定的な順序で並ぶことを検証します。
	/// </summary>
	[Fact]
	public void Compare_LeadingZeros_SortsDeterministically() {
		var sorted = Sort("m1.jpg", "m01.jpg", "m001.jpg", "m2.jpg", "m02.jpg", "m10.jpg");

		sorted.ShouldBe(["m001.jpg", "m01.jpg", "m1.jpg", "m02.jpg", "m2.jpg", "m10.jpg"]);
	}

	/// <summary>
	/// ベース名と拡張子を分けて比較することで、記号や拡張子の違いでも自然順が保たれることを検証します。
	/// </summary>
	[Fact]
	public void Compare_StemAndExtensionSeparated_SortsNaturally() {
		var sorted = Sort("m1_2.jpg", "m1-2.jpg", "m1 (2).jpg", "m1.jpg", "m2.jpg", "m10.jpg");

		sorted[0].ShouldBe("m1.jpg");
		sorted[^2].ShouldBe("m2.jpg");
		sorted[^1].ShouldBe("m10.jpg");

		Sort("cover_back.jpg", "cover.jpg").ShouldBe(["cover.jpg", "cover_back.jpg"]);
		Sort("m1.png", "m1.jpg").ShouldBe(["m1.jpg", "m1.png"]);
	}

	/// <summary>
	/// サブディレクトリを含むパスが階層ごとに自然順で並ぶことを検証します。
	/// </summary>
	[Fact]
	public void Compare_Subdirectories_SortsSegmentBySegment() {
		var sorted = Sort("vol10/p1.jpg", "vol2/p1.jpg", "vol1/p10.jpg", "vol1/p2.jpg", "vol1/p1.jpg");

		sorted.ShouldBe(["vol1/p1.jpg", "vol1/p2.jpg", "vol1/p10.jpg", "vol2/p1.jpg", "vol10/p1.jpg"]);
	}

	/// <summary>
	/// 接頭辞が重複するフォルダ名が親フォルダ単位でまとまって並ぶことを検証します。
	/// </summary>
	[Fact]
	public void Compare_PrefixOverlappingFolders_KeepsFolderTogether() {
		var sorted = Sort("vol1-extra/p1.jpg", "vol1/p1.jpg", "vol1_bonus/p1.jpg", "vol2/p1.jpg");

		sorted[0].ShouldBe("vol1/p1.jpg");
		sorted[^1].ShouldBe("vol2/p1.jpg");
	}

	/// <summary>
	/// ルートのファイルとサブディレクトリ内のファイルが混在しても自然順で並ぶことを検証します。
	/// </summary>
	[Fact]
	public void Compare_RootFilesAndSubdirectories_SortsNaturally() {
		var sorted = Sort("01_ch1/p1.jpg", "00_cover.jpg", "99_afterword.jpg");

		sorted.ShouldBe(["00_cover.jpg", "01_ch1/p1.jpg", "99_afterword.jpg"]);
	}

	/// <summary>
	/// ゼロ埋め違いの別フォルダ（<c>ch01/</c> と <c>ch1/</c>）の中身が混ざらずフォルダ単位で並ぶことを検証します。
	/// </summary>
	[Fact]
	public void Compare_ZeroPaddedFolders_DoesNotInterleaveEntries() {
		var sorted = Sort("ch1/p1.jpg", "ch01/p2.jpg", "ch1/p2.jpg", "ch01/p1.jpg");

		sorted.ShouldBe(["ch01/p1.jpg", "ch01/p2.jpg", "ch1/p1.jpg", "ch1/p2.jpg"]);
	}

	/// <summary>
	/// パス区切り文字に <c>/</c> と <c>\</c> が混在していても同じ階層として自然順で並ぶことを検証します。
	/// </summary>
	[Fact]
	public void Compare_MixedSeparators_NormalizesHierarchy() {
		var sorted = Sort(@"dir\p10.jpg", "dir/p2.jpg", @"dir\p1.jpg");

		sorted.ShouldBe([@"dir\p1.jpg", "dir/p2.jpg", @"dir\p10.jpg"]);
	}

	/// <summary>
	/// 大文字小文字が混在しても自然順で並ぶことを検証します。
	/// </summary>
	[Fact]
	public void Compare_MixedCase_SortsCaseInsensitively() {
		var sorted = Sort("M10.JPG", "m2.jpg", "M1.jpg");

		sorted.ShouldBe(["M1.jpg", "m2.jpg", "M10.JPG"]);
	}

	/// <summary>
	/// <see cref="ulong.MaxValue"/> を超える巨大桁数の数値でもオーバーフローせず比較できることを検証します。
	/// </summary>
	[Fact]
	public void Compare_VeryLargeNumbers_DoesNotOverflow() {
		var a = "img_999999999999999999999999999999.jpg";
		var b = "img_1000000000000000000000000000000.jpg";

		var sorted = Sort(b, a);

		sorted.ShouldBe([a, b]);
	}

	/// <summary>
	/// 日本語や全角数字を含むファイル名が自然順で並ぶことを検証します。
	/// </summary>
	[Fact]
	public void Compare_JapaneseAndFullWidthDigits_SortsNaturally() {
		Sort("第10話.jpg", "第2話.jpg", "第1話.jpg").ShouldBe(["第1話.jpg", "第2話.jpg", "第10話.jpg"]);
		Sort("第１０話.jpg", "第２話.jpg", "第１話.jpg").ShouldBe(["第１話.jpg", "第２話.jpg", "第１０話.jpg"]);
	}

	/// <summary>
	/// null・空文字列・先頭ドット・拡張子なし・先頭/連続スラッシュなどの境界値を安全に比較できることを検証します。
	/// </summary>
	[Fact]
	public void Compare_EdgeCases_HandlesSafely() {
		var comparer = ArchiveEntryNameComparer.Instance;

		comparer.Compare(null, null).ShouldBe(0);
		comparer.Compare(null, "").ShouldBeLessThan(0);
		comparer.Compare("", null).ShouldBeGreaterThan(0);
		comparer.Compare("", "").ShouldBe(0);

		Sort(".hidden", "a", "a.txt", "/a.jpg", "a//b.jpg", "a/b.jpg").Length.ShouldBe(6);
	}

	/// <summary>
	/// 多様なエントリ名の組み合わせに対して比較器が厳密な全順序性（反射律・反対称律・推移律）を満たすことを検証します。
	/// </summary>
	[Fact]
	public void Compare_DiverseInputs_SatisfiesTotalOrder() {
		string?[] samples = [
			null,
			"",
			".hidden",
			"00_cover.jpg",
			"cover.jpg",
			"cover_back.jpg",
			"m1.jpg",
			"m01.jpg",
			"m001.jpg",
			"M1.JPG",
			"m1.png",
			"m1-2.jpg",
			"m1_2.jpg",
			"m1 (2).jpg",
			"m2.jpg",
			"m10.jpg",
			"ch1/p1.jpg",
			"ch01/p1.jpg",
			@"ch1\p2.jpg",
			"ch1/p10.jpg",
			"vol1/p1.jpg",
			"vol1-extra/p1.jpg",
			"vol2/p1.jpg",
			"第1話.jpg",
			"第2話.jpg",
			"第10話.jpg",
			"第１話.jpg",
			"第２話.jpg",
			"第１０話.jpg"
		];

		var comparer = ArchiveEntryNameComparer.Instance;

		for (var i = 0; i < samples.Length; i++) {
			comparer.Compare(samples[i], samples[i]).ShouldBe(0);

			for (var j = 0; j < samples.Length; j++) {
				var cmpIJ = comparer.Compare(samples[i], samples[j]);
				var cmpJI = comparer.Compare(samples[j], samples[i]);

				Math.Sign(cmpIJ).ShouldBe(-Math.Sign(cmpJI));

				for (var k = 0; k < samples.Length; k++) {
					var cmpJK = comparer.Compare(samples[j], samples[k]);
					var cmpIK = comparer.Compare(samples[i], samples[k]);

					if (cmpIJ <= 0 && cmpJK <= 0) {
						cmpIK.ShouldBeLessThanOrEqualTo(0);
					}
					if (cmpIJ < 0 && cmpJK <= 0) {
						cmpIK.ShouldBeLessThan(0);
					}
					if (cmpIJ <= 0 && cmpJK < 0) {
						cmpIK.ShouldBeLessThan(0);
					}
				}
			}
		}
	}
}