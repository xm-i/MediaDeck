using MediaDeck.Composition.Interfaces.Services;
using MediaDeck.Composition.Interfaces.Tags;
using MediaDeck.Core.Models.Tags;
using MediaDeck.Core.Services.AnnotationImport;
using MediaDeck.Core.Services.Database;
using MediaDeck.ViewModels.Tools;
using Moq;
using R3;
using Shouldly;

namespace MediaDeck.Core.Tests.ViewModels.Tools;

/// <summary>
/// <see cref="AnnotationImportSelectionViewModel"/> の単体テスト。
/// </summary>
public sealed class AnnotationImportSelectionViewModelTests : IAsyncLifetime {
	private readonly SqliteTestDbFactory _dbFactory = new();
	private readonly DatabaseWriteCoordinator _writeCoordinator = new();
	private readonly Mock<IFilePathService> _filePathService = new();
	private readonly TagsManager _tagsManager;
	private readonly AnnotationImportSelectionViewModel _sut;

	/// <summary>
	/// テスト対象と、テスト用のデータベースを初期化します。
	/// </summary>
	public AnnotationImportSelectionViewModelTests() {
		this._tagsManager = new TagsManager(this._dbFactory, new TagModelFactory(), this._writeCoordinator);
		this._sut = new AnnotationImportSelectionViewModel(this._tagsManager, this._filePathService.Object, new StubStringProvider());
	}

	/// <inheritdoc />
	public Task InitializeAsync() {
		return this._tagsManager.InitializeAsync();
	}

	/// <inheritdoc />
	public Task DisposeAsync() {
		this._sut.Dispose();
		this._tagsManager.Dispose();
		this._writeCoordinator.Dispose();
		this._dbFactory.Dispose();
		return Task.CompletedTask;
	}

	/// <summary>
	/// 先頭のファイルを選んだ状態で表示し、評価・複数のタグに当てはまるキーワード・残りのタグの順に並べることを検証します。
	/// </summary>
	[Fact]
	public async Task Show_ListsOptionsOfFirstFile() {
		var animal = await this.CreateTagAsync("動物");
		var cat = new AnnotationTag("ネコ", await this.CreateTagAsync("ネコ"));
		var calico = await this.CreateTagAsync("三毛猫");
		await this._tagsManager.SetParentTagAsync(calico, animal);
		var place = new AnnotationTag("場所", null);
		var tokyo = new AnnotationTag("東京", null) { Parent = place };
		var trip = new AnnotationTag("旅行", await this.CreateTagAsync("旅行"));

		this._sut.Show([
			CreateFile(1, 4, new("trip", [trip]), new("CAT", [cat, new("三毛猫", calico)]), new("東京", [tokyo])),
			CreateFile(2, null, new KeywordMatch("東京", [tokyo]))]);

		// 名前の並び順は言語の設定によって変わる
		string[] selectedNames = ["旅行", "ネコ", "東京"];
		this._sut.Files.Value.Select(x => (x.ToString(), x.HasMultipleCandidates)).ShouldBe([("1.jpg, ★★★★  " + string.Join(", ", selectedNames.Order(StringComparer.CurrentCulture)), true), ("2.jpg, 東京", false)]);
		this._sut.FirstFile.Value.ShouldBe(this._sut.Files.Value[0]);
		this._sut.SelectedFiles.Value.ShouldBe([this._sut.Files.Value[0]]);
		(this._sut.SelectedFilesTitle.Value, this._sut.SelectedFilesDetail.Value).ShouldBe(("1.jpg", Path.GetDirectoryName("/media/1.jpg")));
		var options = this.GetOptions();
		options[..6].ShouldBe([
			"# AnnotationImport_RateSection", "★★★★|||True",
			"# AnnotationImport_MultipleSection", "ネコ|||True", "三毛猫|動物||False",
			"# AnnotationImport_TagSection"]);
		options[6..].ShouldBe(["旅行|AnnotationImport_KeywordDetail||True", "東京 (new)|場所||True"], ignoreOrder: true);
		// 「場所」も一緒に作る
		this._sut.Summary.Value.ShouldBe(new AnnotationImportSummary(1, 2, 2));
	}

	/// <summary>
	/// 行で選んだことが、そのファイルだけに反映されることを検証します。
	/// </summary>
	[Fact]
	public void Option_ChangesOnlySelectedFile() {
		var a = new AnnotationTag("A", null);
		var b = new AnnotationTag("B", null);
		this._sut.Show([CreateFile(1, 3, new("A", [a]), new("B", [b])), CreateFile(2, 5, new KeywordMatch("A", [a]))]);

		this.FindOption("A").IsSelected.Value = false;
		this.FindOption("★★★").IsSelected.Value = false;

		this._sut.Files.Value.Select(x => x.ContentText.Value).ShouldBe(["B", "★★★★★  A"]);
		this._sut.Summary.Value.ShouldBe(new AnnotationImportSummary(1, 2, 2));
		this._sut.GetSelections().Select(x => (x.MediaItemId, x.Rate, string.Join(',', x.Tags.Select(tag => tag.Name)))).ShouldBe([(1, null, "B"), (2, 5, "A")]);

		this.FindOption("B").IsSelected.Value = false;

		this._sut.Files.Value[0].ContentText.Value.ShouldBe("AnnotationImport_NotImported");
		this._sut.Summary.Value.ShouldBe(new AnnotationImportSummary(1, 1, 1));
		this._sut.GetSelections().ShouldHaveSingleItem().MediaItemId.ShouldBe(2);
	}

	/// <summary>
	/// 複数のファイルを選ぶと、付けられるファイルの数と、一部だけに付けるかどうかを出し、まとめて選べることを検証します。
	/// </summary>
	[Fact]
	public void MultipleFiles_AreChangedTogether() {
		var a = new AnnotationTag("A", null);
		var b = new AnnotationTag("B", null);
		this._sut.Show([CreateFile(1, 3, new("A", [a]), new("B", [b])), CreateFile(2, 5, new KeywordMatch("A", [a])), CreateFile(3, null, new KeywordMatch("A", [a]))]);
		this.FindOption("A").IsSelected.Value = false;

		this._sut.SelectedFiles.Value = this._sut.Files.Value;

		(this._sut.SelectedFilesTitle.Value, this._sut.SelectedFilesDetail.Value).ShouldBe(("AnnotationImport_SelectedFiles", string.Empty));
		this.GetOptions().ShouldBe([
			"# AnnotationImport_RateSection", "★★★★★, ★★★||2|True",
			"# AnnotationImport_TagSection", "A (new)||3|null", "B (new)||1|True"]);

		this.FindOption("A").IsSelected.Value = true;
		this._sut.Files.Value.Select(x => x.ContentText.Value).ShouldBe(["★★★  A, B", "★★★★★  A", "A"]);
		this.FindOption("A").IsSelected.Value = false;
		this._sut.Files.Value.Select(x => x.ContentText.Value).ShouldBe(["★★★  B", "★★★★★", "AnnotationImport_NotImported"]);
	}

	/// <summary>
	/// 選んでいるファイルだけを、まとめて外したり、最初の選択に戻したりできることを検証します。
	/// </summary>
	[Fact]
	public void Commands_UpdateSelectedFiles() {
		var a = new AnnotationTag("A", null);
		var b = new AnnotationTag("B", null);
		KeywordMatch keyword = new("AB", [a, b]);
		this._sut.Show([CreateFile(1, 3, keyword), CreateFile(2, 5, keyword)]);

		this._sut.SelectNothingCommand.Execute(Unit.Default);
		this._sut.Files.Value.Select(x => x.ContentText.Value).ShouldBe(["AnnotationImport_NotImported", "★★★★★  A"]);
		this.GetOptions().ShouldBe(["# AnnotationImport_RateSection", "★★★|||False", "# AnnotationImport_MultipleSection", "A (new)|||False", "B (new)|||False"]);
		this._sut.Summary.Value.ShouldBe(new AnnotationImportSummary(1, 1, 1));

		this.FindOption("B").IsSelected.Value = true;
		this._sut.SelectDefaultCommand.Execute(Unit.Default);
		this._sut.Files.Value.Select(x => x.ContentText.Value).ShouldBe(["★★★  A", "★★★★★  A"]);
		this.GetOptions().ShouldBe(["# AnnotationImport_RateSection", "★★★|||True", "# AnnotationImport_MultipleSection", "A (new)|||True", "B (new)|||False"]);

		this._sut.SelectedFiles.Value = [];
		(this._sut.HasSelectedFiles.Value, this._sut.SelectNothingCommand.CanExecute(), this._sut.SelectDefaultCommand.CanExecute(), this._sut.Options.Value.Count).ShouldBe((false, false, false, 0));
	}

	/// <summary>
	/// 同じタグに当てはまるキーワードが複数あっても、タグは 1 か所だけに出し、外すと付かなくなることを検証します。
	/// </summary>
	[Fact]
	public async Task SameTag_IsListedOnce() {
		var cat = new AnnotationTag("猫", await this.CreateTagAsync("猫"));
		var other = new AnnotationTag("ネコ", await this.CreateTagAsync("ネコ"));
		this._sut.Show([CreateFile(1, null, new("猫", [cat]), new("CAT", [other, cat])), CreateFile(2, null, new("cat", [cat]), new("neko", [cat]))]);

		this.GetOptions().ShouldBe(["# AnnotationImport_MultipleSection", "ネコ|||True", "猫|||True"]);
		this.FindOption("猫").IsSelected.Value = false;
		this._sut.Files.Value[0].ContentText.Value.ShouldBe("ネコ");

		this._sut.SelectedFiles.Value = [this._sut.Files.Value[1]];
		this.GetOptions().ShouldBe(["# AnnotationImport_TagSection", "猫|AnnotationImport_KeywordDetail||True"]);
		this.FindOption("猫").IsSelected.Value = false;
		this._sut.GetSelections().ShouldHaveSingleItem().MediaItemId.ShouldBe(1);
	}

	/// <summary>
	/// サムネイルがあるファイルは、そのサムネイルの場所を使うことを検証します。
	/// </summary>
	[Fact]
	public void ThumbnailUri_UsesSavedSize() {
		this._filePathService.Setup(x => x.GetThumbnailAbsoluteFilePath("ab/c.jpg", 200)).Returns("/thumbs/200/ab/c.jpg");

		this._sut.Show([new(new(1, "/media/1.jpg", "ab/c.jpg", 200), 4, []), CreateFile(2, 4)]);

		this._sut.Files.Value[0].ThumbnailUri.ShouldEndWith("/thumbs/200/ab/c.jpg");
		this._sut.Files.Value[1].ThumbnailUri.ShouldNotBeNullOrEmpty();
	}

	/// <summary>
	/// 取り込めるものがあるファイルを作ります。
	/// </summary>
	/// <param name="id">ファイルの ID</param>
	/// <param name="rate">評価</param>
	/// <param name="keywords">キーワード</param>
	/// <returns>ファイル</returns>
	private static AnnotationImportFile CreateFile(long id, int? rate, params KeywordMatch[] keywords) {
		return new(new(id, $"/media/{id}.jpg", null, 0), rate, keywords);
	}

	/// <summary>
	/// タグを作ります。
	/// </summary>
	/// <param name="name">タグ名</param>
	/// <returns>作ったタグ</returns>
	private async Task<ITagModel> CreateTagAsync(string name) {
		return (await this._tagsManager.CreateTagImmediatelyAsync(null, name, null, string.Empty, [])).ShouldNotBeNull();
	}

	/// <summary>
	/// 並んでいる見出しと行を、比べやすい文字列で取得します。
	/// </summary>
	/// <returns>見出しは「# 見出し」、行は「タイトル|見分けるための表示|件数|選択の状態」。新しく作るタグには (new) を付ける</returns>
	private string[] GetOptions() {
		return [.. this._sut.Options.Value.Select(x => x switch {
			AnnotationImportOptionHeader header => $"# {header.Title}",
			AnnotationImportOptionViewModel option => $"{option.Title}{(option.IsNewTag ? " (new)" : string.Empty)}|{option.Detail}|{option.FileCountText}|{option.IsSelected.Value?.ToString() ?? "null"}",
			_ => throw new InvalidOperationException()
		})];
	}

	/// <summary>
	/// 表示から、付ける評価かタグの行を取得します。
	/// </summary>
	/// <param name="title">評価かタグの表示</param>
	/// <returns>行</returns>
	private AnnotationImportOptionViewModel FindOption(string title) {
		return this._sut.Options.Value.OfType<AnnotationImportOptionViewModel>().Single(x => x.Title == title);
	}
}