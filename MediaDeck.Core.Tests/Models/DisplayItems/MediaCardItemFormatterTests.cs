using System.Globalization;
using MediaDeck.Common.Base;
using MediaDeck.Composition.Constants;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces;
using MediaDeck.Composition.Interfaces.MediaItemTypes.Models;
using MediaDeck.Composition.Interfaces.Tags;
using MediaDeck.Composition.Objects;
using MediaDeck.Composition.Stores.Config.Model;
using MediaDeck.Core.Models.DisplayItems;
using Moq;
using Shouldly;

namespace MediaDeck.Core.Tests.Models.DisplayItems;

/// <summary>
/// <see cref="MediaCardItemFormatter"/> の単体テスト。
/// </summary>
public sealed class MediaCardItemFormatterTests : IDisposable {
	private static readonly DateTime _baseTime = new(2026, 11, 2, 9, 12, 30);
	private readonly CultureInfo _originalCulture = CultureInfo.CurrentCulture;
	private readonly CultureInfo _originalUICulture = CultureInfo.CurrentUICulture;
	private readonly MediaCardItemFormatter _sut;

	/// <summary>
	/// 書式が実行環境の地域設定に左右されないよう、カルチャを固定します。
	/// </summary>
	public MediaCardItemFormatterTests() {
		CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
		CultureInfo.CurrentUICulture = CultureInfo.InvariantCulture;
		var stringProvider = new Mock<IStringProvider>();
		stringProvider.Setup(x => x.GetString(It.IsAny<string>())).Returns((string key) => key == "Common_ListSeparator" ? ", " : key);
		stringProvider.Setup(x => x.GetString(It.IsAny<string>(), It.IsAny<object?[]>()))
			.Returns((string key, object?[] args) => key == "SearchToken_ToolTipFormat" ? $"{args[0]}: {args[1]}" : $"{key}({string.Join('|', args)})");
		stringProvider.Setup(x => x.GetPluralString(It.IsAny<string>(), It.IsAny<long>(), It.IsAny<object?[]>()))
			.Returns((string key, long count, object?[] _) => $"{key}({count})");
		this._sut = new MediaCardItemFormatter(stringProvider.Object, TestCustomProperties.CreateManager());
	}

	/// <summary>
	/// カルチャを元に戻します。
	/// </summary>
	public void Dispose() {
		CultureInfo.CurrentCulture = this._originalCulture;
		CultureInfo.CurrentUICulture = this._originalUICulture;
	}

	/// <summary>
	/// 値のあるファイルで、項目ごとの文字列になることを検証します。
	/// </summary>
	[Theory]
	[InlineData(DisplayItemIds.FileName, "clip.mp4")]
	[InlineData(DisplayItemIds.FilePath, "/media/clip.mp4")]
	[InlineData(DisplayItemIds.MediaType, "MP4")]
	[InlineData(DisplayItemIds.DisplayTime, "11/02/2026 09:12")]
	[InlineData(DisplayItemIds.TakenTime, "11/02/2026 09:12")]
	[InlineData(DisplayItemIds.CreationTime, "11/03/2026 09:12")]
	[InlineData(DisplayItemIds.ModifiedTime, "11/04/2026 09:12")]
	[InlineData(DisplayItemIds.LastAccessTime, "11/05/2026 09:12")]
	[InlineData(DisplayItemIds.LastViewedTime, "11/06/2026 09:12")]
	[InlineData(DisplayItemIds.RegisteredTime, "11/07/2026 09:12")]
	[InlineData(DisplayItemIds.Camera, "Camera A")]
	[InlineData(DisplayItemIds.Lens, "Lens A")]
	[InlineData(DisplayItemIds.FileSize, "2.00 KB")]
	[InlineData(DisplayItemIds.Resolution, "1920×1080")]
	[InlineData(DisplayItemIds.Duration, "1:23")]
	[InlineData(DisplayItemIds.Rate, "4")]
	[InlineData(DisplayItemIds.UsageCount, "1,234")]
	[InlineData(DisplayItemIds.Description, "1 行目")]
	[InlineData(DisplayItemIds.Tags, "空, 海")]
	public void Format_ReturnsText(string itemId, string expected) {
		this._sut.Format(itemId, CreateFile().Object).Text.ShouldBe(expected);
	}

	/// <summary>
	/// カードに表示できるすべての項目を文字列にでき、グリフの有無が <see cref="MediaCardItemFormatter.HasGlyph"/> と一致し、
	/// 値のないファイルでは、必ず値のある項目だけが文字列になることを検証します。
	/// </summary>
	[Fact]
	public void Format_CoversAllCardItems() {
		var file = CreateFile(isFavorite: true).Object;
		var emptyFile = new Mock<IMediaItemModel>();
		emptyFile.SetupGet(x => x.FilePath).Returns("/media/noextension");
		emptyFile.SetupGet(x => x.Rate).Returns(-1);
		emptyFile.SetupGet(x => x.Description).Returns(string.Empty);
		emptyFile.SetupGet(x => x.Tags).Returns([]);
		foreach (var time in new System.Linq.Expressions.Expression<Func<IMediaItemModel, DateTime>>[] {
			x => x.CreationTime,
			x => x.ModifiedTime,
			x => x.LastAccessTime,
			x => x.RegisteredTime,
		}) {
			emptyFile.SetupGet(time).Returns(_baseTime);
		}

		foreach (var itemId in DisplayItemCatalog.OverlayItems.Union(DisplayItemCatalog.InfoItems)) {
			(this._sut.Format(itemId, file).Glyph is not null).ShouldBe(MediaCardItemFormatter.HasGlyph(itemId), itemId);
			(this._sut.Format(itemId, emptyFile.Object).Text.Length > 0).ShouldBe(MediaCardItemFormatter.AlwaysHasText(itemId), itemId);
		}
		Should.Throw<ArgumentOutOfRangeException>(() => this._sut.Format(DisplayItemIds.Metadata, file));
	}

	/// <summary>
	/// 撮影日時がないファイルでは、「日時（撮影または作成）」が作成日時になることを検証します。
	/// </summary>
	/// <param name="hasDefaultTakenTime">撮影日時が、記録のないことを表す既定値になっているかどうか</param>
	[Theory]
	[InlineData(false)]
	[InlineData(true)]
	public void Format_DisplayTime_FallsBackToCreationTime(bool hasDefaultTakenTime) {
		var file = CreateFile();
		file.SetupGet(x => x.TakenTime).Returns(hasDefaultTakenTime ? default(DateTime) : null);

		this._sut.Format(DisplayItemIds.DisplayTime, file.Object).Text.ShouldBe("11/03/2026 09:12");
		this._sut.Format(DisplayItemIds.TakenTime, file.Object).IsEmpty.ShouldBeTrue();
	}

	/// <summary>
	/// お気に入りと評価は、付いているファイルだけに表示することを検証します。
	/// </summary>
	[Fact]
	public void Format_FavoriteAndRate_AreEmptyWhenNotSet() {
		this._sut.Format(DisplayItemIds.Favorite, CreateFile(isFavorite: true).Object).IsEmpty.ShouldBeFalse();
		this._sut.Format(DisplayItemIds.Favorite, CreateFile().Object).IsEmpty.ShouldBeTrue();

		var unrated = CreateFile();
		unrated.SetupGet(x => x.Rate).Returns(-1);
		this._sut.Format(DisplayItemIds.Rate, unrated.Object).IsEmpty.ShouldBeTrue();
	}

	/// <summary>
	/// 種類は、フォルダのときだけ拡張子ではなく名前にし、種類ごとに違うグリフを付けることを検証します。
	/// </summary>
	[Fact]
	public void Format_MediaType_UsesFolderNameAndGlyphPerType() {
		var glyphs = Enum.GetValues<MediaType>().Select(mediaType => {
			var file = CreateFile();
			file.SetupGet(x => x.MediaType).Returns(mediaType);
			var content = this._sut.Format(DisplayItemIds.MediaType, file.Object);
			content.Text.ShouldBe(mediaType == MediaType.FolderGroup ? "FolderGroup_Badge" : "MP4");
			return content.Glyph;
		}).ToArray();

		glyphs.Distinct().Count().ShouldBe(glyphs.Length);
	}

	/// <summary>
	/// ページ数とファイル数は、種類に合わせた単位になることを検証します。
	/// </summary>
	[Theory]
	[InlineData(MediaType.Pdf, "Pdf_PagesCountFormat(12)")]
	[InlineData(MediaType.Archive, "Archive_FilesCountFormat(12)")]
	public void Format_FileCount_UsesUnitPerType(MediaType mediaType, string expected) {
		var file = CreateFile();
		file.SetupGet(x => x.MediaType).Returns(mediaType);
		file.SetupGet(x => x.FileCount).Returns(12);

		this._sut.Format(DisplayItemIds.FileCount, file.Object).Text.ShouldBe(expected);
	}

	/// <summary>
	/// 削除されたタグを含めないことを検証します。
	/// </summary>
	[Fact]
	public void Format_Tags_SkipsDeletedTags() {
		var file = CreateFile();
		file.SetupGet(x => x.Tags).Returns([CreateTag(1, "空", null, DisposeState.Disposed), CreateTag(2, "海", null)]);

		this._sut.Format(DisplayItemIds.Tags, file.Object).Text.ShouldBe("海");
	}

	/// <summary>
	/// 統合されたタグが統合先のタグとして 1 回だけ示されることを検証します。
	/// </summary>
	[Fact]
	public void Format_Tags_ShowsMergeTargetOnce() {
		var target = CreateTag(1, "猫", null);
		var source = Mock.Of<ITagModel>(x => x.TagId == 2 && x.TagName == "ネコ" && x.DisposeState == DisposeState.Disposed && x.MergedInto == target);
		var file = CreateFile();
		file.SetupGet(x => x.Tags).Returns([source, target]);

		this._sut.Format(DisplayItemIds.Tags, file.Object).Text.ShouldBe("猫");
	}

	/// <summary>
	/// ツールチップが 1 項目 1 行になり、見ただけでは分からない項目には名前を添え、説明は全文を、値のない項目は除いて示すことを検証します。
	/// </summary>
	[Fact]
	public void FormatToolTip_ShowsOneItemPerLine() {
		var file = CreateFile(isFavorite: true);
		file.SetupGet(x => x.LensModel).Returns(string.Empty);

		this._sut.FormatToolTip(
			[DisplayItemIds.FileName, DisplayItemIds.FilePath, DisplayItemIds.Favorite, DisplayItemIds.ModifiedTime, DisplayItemIds.Lens, DisplayItemIds.Duration, DisplayItemIds.Resolution, DisplayItemIds.Description],
			file.Object)
			.ShouldBe(string.Join(
				'\n',
				"clip.mp4",
				"/media/clip.mp4",
				"SearchProperty_IsFavorite",
				"Details_Property_ModifiedTime: 11/04/2026 09:12",
				"1:23",
				"1920×1080",
				"SearchProperty_Description: \n 1 行目 \n2 行目"));
	}

	/// <summary>
	/// 値のある項目が 1 つもないときは、ツールチップを出さないことを検証します。
	/// </summary>
	[Fact]
	public void FormatToolTip_WithoutValues_ReturnsNull() {
		var file = CreateFile();
		file.SetupGet(x => x.LensModel).Returns(string.Empty);

		this._sut.FormatToolTip([DisplayItemIds.Lens, DisplayItemIds.Favorite], file.Object).ShouldBeNull();
		this._sut.FormatToolTip([], file.Object).ShouldBeNull();
	}

	/// <summary>
	/// ツールチップに表示できるすべての項目を、値があれば文字列にできることを検証します。
	/// </summary>
	[Fact]
	public void FormatToolTip_CoversAllToolTipItems() {
		var file = CreateFile(isFavorite: true);
		file.SetupGet(x => x.FileCount).Returns(12);

		foreach (var itemId in DisplayItemCatalog.ToolTipItems) {
			this._sut.FormatToolTip([itemId], file.Object).ShouldNotBeNullOrWhiteSpace(itemId);
		}
	}

	/// <summary>
	/// 変えた設定が、次にツールチップを出すときから反映されることを検証します。
	/// </summary>
	[Fact]
	public void ToolTipProvider_UsesCurrentSettings() {
		var config = new DisplayItemsConfigModel();
		var provider = new MediaItemToolTipProvider(config, this._sut);
		var file = CreateFile().Object;

		provider.GetText(file).ShouldBe("/media/clip.mp4\n11/02/2026 09:12\n1920×1080");

		config.ToolTipItems.Value = [new(DisplayItemIds.FileSize), new(DisplayItemIds.FileName)];
		provider.GetText(file).ShouldBe("2.00 KB\nclip.mp4");

		config.ToolTipItems.Value = [];
		provider.GetText(file).ShouldBeNull();
	}

	/// <summary>
	/// すべての値を持つファイルのモックを作成します。
	/// </summary>
	/// <param name="isFavorite">お気に入りかどうか</param>
	/// <returns>ファイルのモック</returns>
	private static Mock<IMediaItemModel> CreateFile(bool isFavorite = false) {
		var file = new Mock<IMediaItemModel>();
		file.SetupGet(x => x.FilePath).Returns("/media/clip.mp4");
		file.SetupGet(x => x.MediaType).Returns(MediaType.Video);
		file.SetupGet(x => x.IsFavorite).Returns(isFavorite);
		file.SetupGet(x => x.Rate).Returns(4);
		file.SetupGet(x => x.TakenTime).Returns(_baseTime);
		file.SetupGet(x => x.CreationTime).Returns(_baseTime.AddDays(1));
		file.SetupGet(x => x.ModifiedTime).Returns(_baseTime.AddDays(2));
		file.SetupGet(x => x.LastAccessTime).Returns(_baseTime.AddDays(3));
		file.SetupGet(x => x.LastViewedTime).Returns(_baseTime.AddDays(4));
		file.SetupGet(x => x.RegisteredTime).Returns(_baseTime.AddDays(5));
		file.SetupGet(x => x.CameraModel).Returns("Camera A");
		file.SetupGet(x => x.LensModel).Returns("Lens A");
		file.SetupGet(x => x.FileSize).Returns(2048);
		file.SetupGet(x => x.Resolution).Returns(new ComparableSize(1920, 1080));
		file.SetupGet(x => x.Duration).Returns(83.9);
		file.SetupGet(x => x.UsageCount).Returns(1234);
		file.SetupGet(x => x.Description).Returns("\n 1 行目 \n2 行目");
		// カテゴリの順、同じカテゴリの中では名前の順、カテゴリのないタグは最後になる
		file.SetupGet(x => x.Tags).Returns([CreateTag(1, "海", null), CreateTag(2, "空", 1)]);
		return file;
	}

	/// <summary>
	/// タグのスタブを作成します。
	/// </summary>
	/// <param name="tagId">タグの ID</param>
	/// <param name="name">名前</param>
	/// <param name="categoryId">カテゴリの ID</param>
	/// <param name="disposeState">破棄の状態</param>
	/// <returns>タグ</returns>
	private static ITagModel CreateTag(int tagId, string name, int? categoryId, DisposeState disposeState = DisposeState.NotDisposed) {
		var tag = new Mock<ITagModel>();
		tag.SetupGet(x => x.TagId).Returns(tagId);
		tag.SetupGet(x => x.TagName).Returns(name);
		tag.SetupGet(x => x.TagCategoryId).Returns(categoryId);
		tag.SetupGet(x => x.DisposeState).Returns(disposeState);
		return tag.Object;
	}
}