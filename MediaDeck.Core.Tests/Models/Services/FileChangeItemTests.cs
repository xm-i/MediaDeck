using MediaDeck.Core.Services.FileChangeMonitor;

namespace MediaDeck.Core.Tests.Models.Services;

/// <summary>
/// <see cref="FileChangeItem"/> のテストクラスです。
/// </summary>
public class FileChangeItemTests {
	/// <summary>
	/// デフォルト値が正しく設定されているかをテストします。
	/// </summary>
	[Fact]
	public void DefaultConstructor_SetsExpectedDefaultValues() {
		// Arrange & Act
		var before = DateTime.UtcNow;
		var item = new FileChangeItem();
		var after = DateTime.UtcNow;

		// Assert
		Assert.Null(item.MediaItemId);

		// CreatedAt は作成したときの時刻であることを確認
		Assert.InRange(item.CreatedAt, before, after);

		Assert.False(item.IsPending);
		Assert.Equal(string.Empty, item.OldPath);
		Assert.Equal(string.Empty, item.NewPath);
		Assert.Equal(default, item.ChangeType);
		Assert.False(item.IsHashing);
		Assert.Equal(0, item.FileSize);
		Assert.Equal(string.Empty, item.OldHash);
		Assert.Equal(string.Empty, item.NewHash);
	}

	/// <summary>
	/// 各プロパティの Get/Set が正しく動作するかをテストします。
	/// </summary>
	[Fact]
	public void Properties_CanBeSetAndRetrieved() {
		// Arrange
		var item = new FileChangeItem();
		var now = DateTime.UtcNow;

		// Act
		item.MediaItemId = 123;
		item.CreatedAt = now;
		item.IsPending = true;
		item.OldPath = "C:\\old\\path.txt";
		item.NewPath = "C:\\new\\path.txt";
		item.ChangeType = FileChangeType.Moved;
		item.IsHashing = true;
		item.FileSize = 1024;
		item.OldHash = "oldhash";
		item.NewHash = "newhash";

		// Assert
		Assert.Equal(123, item.MediaItemId);
		Assert.Equal(now, item.CreatedAt);
		Assert.True(item.IsPending);
		Assert.Equal("C:\\old\\path.txt", item.OldPath);
		Assert.Equal("C:\\new\\path.txt", item.NewPath);
		Assert.Equal(FileChangeType.Moved, item.ChangeType);
		Assert.True(item.IsHashing);
		Assert.Equal(1024, item.FileSize);
		Assert.Equal("oldhash", item.OldHash);
		Assert.Equal("newhash", item.NewHash);
	}

	/// <summary>
	/// <see cref="FileChangeItem.GetChangeTypeText"/> が変更種別に応じたリソースキーでローカライズされたテキストを返すかをテストします。
	/// </summary>
	[Theory]
	[InlineData(FileChangeType.Deleted, "FileChangeType_Deleted")]
	[InlineData(FileChangeType.Renamed, "FileChangeType_Renamed")]
	[InlineData(FileChangeType.Moved, "FileChangeType_Moved")]
	[InlineData(FileChangeType.Added, "FileChangeType_Added")]
	[InlineData((FileChangeType)999, "FileChangeType_Unknown")]
	public void GetChangeTypeText_ReturnsLocalizedKey(FileChangeType changeType, string expectedKey) {
		// Arrange
		var stringProvider = new StubStringProvider();
		var item = new FileChangeItem {
			ChangeType = changeType
		};

		// Act
		var result = item.GetChangeTypeText(stringProvider);

		// Assert
		Assert.Equal(expectedKey, result);
	}

	/// <summary>
	/// <see cref="FileChangeItem.GetChangeTypeText"/> が正しくリソースキーを解決するかをテストします。
	/// </summary>
	[Fact]
	public void GetChangeTypeText_WithValidType_ReturnsExpectedKey() {
		// Arrange
		var stringProvider = new StubStringProvider();
		var item = new FileChangeItem {
			ChangeType = FileChangeType.Added
		};

		// Act
		var result = item.GetChangeTypeText(stringProvider);

		// Assert
		Assert.Equal("FileChangeType_Added", result);
	}
}