using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Tables;
using MediaDeck.Core.Services.DuplicateFileDetector;
using Shouldly;

namespace MediaDeck.Core.Tests.Services.DuplicateFileDetector;

/// <summary>
///     <see cref="DuplicateFileGroup"/> のテストクラスです。
/// </summary>
public class DuplicateFileGroupTests {
	private static MediaItem CreateMediaItem(string filePath, long fileSize = 0) {
		return new MediaItem {
			FileSize = fileSize,
			MediaType = MediaType.Image,
			DirectoryPath = "/test",
			FilePath = filePath,
			Description = "",
			IsUnderFolderGroup = false
		};
	}

	/// <summary>
	///     ファイルが存在する場合、RepresentativeFileNameが最初のファイルパスを返すことを確認します。
	/// </summary>
	[Fact]
	public void RepresentativeFileName_WithFiles_ReturnsFirstFilePath() {
		// Arrange
		var group = new DuplicateFileGroup {
			Hash = "abc123",
			Files = [CreateMediaItem("photo1.jpg"), CreateMediaItem("photo2.jpg")]
		};

		// Act & Assert
		group.RepresentativeFileName.ShouldBe("photo1.jpg");
	}

	/// <summary>
	///     ファイルが空の場合、RepresentativeFileNameがハッシュ値を返すことを確認します。
	/// </summary>
	[Fact]
	public void RepresentativeFileName_EmptyFiles_ReturnsHash() {
		// Arrange
		var group = new DuplicateFileGroup {
			Hash = "abc123",
			Files = []
		};

		// Act & Assert
		group.RepresentativeFileName.ShouldBe("abc123");
	}

	/// <summary>
	///     Hashプロパティが正しく設定されることを確認します。
	/// </summary>
	[Fact]
	public void Hash_IsSetCorrectly() {
		// Arrange
		var group = new DuplicateFileGroup {
			Hash = "def456",
			Files = []
		};

		// Act & Assert
		group.Hash.ShouldBe("def456");
	}

	/// <summary>
	///     FileName が代表ファイルのフルパスからファイル名だけを返すことを確認します。
	/// </summary>
	[Fact]
	public void FileName_WithFiles_ReturnsFileNameOfFirstFile() {
		var group = new DuplicateFileGroup {
			Hash = "abc123",
			Files = [CreateMediaItem(Path.Combine("dir", "sub", "photo1.jpg")), CreateMediaItem(Path.Combine("other", "photo1.jpg"))]
		};

		group.FileName.ShouldBe("photo1.jpg");
	}

	/// <summary>
	///     ファイル数・サイズ・空けられる容量が正しく計算されることを確認します。
	/// </summary>
	[Fact]
	public void SizeProperties_WithThreeFiles_AreCalculated() {
		var group = new DuplicateFileGroup {
			Hash = "abc123",
			Files = [CreateMediaItem("a.jpg", 1000), CreateMediaItem("b.jpg", 1000), CreateMediaItem("c.jpg", 1000)]
		};

		group.FileCount.ShouldBe(3);
		group.FileSize.ShouldBe(1000);
		group.ReclaimableSize.ShouldBe(2000);
	}

	/// <summary>
	///     ファイルが空の場合、サイズと空けられる容量が 0 になることを確認します。
	/// </summary>
	[Fact]
	public void SizeProperties_EmptyFiles_AreZero() {
		var group = new DuplicateFileGroup {
			Hash = "abc123",
			Files = []
		};

		group.FileCount.ShouldBe(0);
		group.FileSize.ShouldBe(0);
		group.ReclaimableSize.ShouldBe(0);
	}
}