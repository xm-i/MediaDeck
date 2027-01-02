using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces.Services;
using MediaDeck.Composition.Stores.Config.Model;
using MediaDeck.MediaItemTypes.Base.Models;
using MediaDeck.MediaItemTypes.Base.ViewModels;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using R3;
using Shouldly;

namespace MediaDeck.Core.Tests.MediaItemTypes;

/// <summary>
/// <see cref="DefaultExecutionProgramConfigViewModel"/> の単体テスト。
/// </summary>
public sealed class DefaultExecutionProgramConfigViewModelTests : IDisposable {
	private readonly ServiceProvider _serviceProvider = new ServiceCollection().BuildServiceProvider();
	private readonly Mock<IFilePickerService> _filePicker = new();
	private readonly ExecutionConfigModel _executionConfig;

	/// <summary>
	/// 設定モデルを用意します。
	/// </summary>
	public DefaultExecutionProgramConfigViewModelTests() {
		this._executionConfig = new ExecutionConfigModel(this._serviceProvider);
	}

	/// <inheritdoc />
	public void Dispose() {
		this._serviceProvider.Dispose();
	}

	/// <summary>
	/// 入力しただけでは元の設定が変わらず、保存したときだけ反映されることを検証します。
	/// </summary>
	[Fact]
	public void Save_WritesDraftToModelOnlyWhenCalled() {
		var model = this.Register(CreateModel(MediaType.Video, @"C:\Tools\old.exe", "Old", "--old {path}", "--old={ms} {path}"));
		using var viewModel = this.CreateViewModel(model);

		viewModel.Path.Value = @"C:\Tools\new.exe";
		viewModel.Name.Value = "New";
		viewModel.Args.Value = "--new {path}";
		viewModel.PositionArgs.Value = "--new={seconds} {path}";

		GetValues(model).ShouldBe((@"C:\Tools\old.exe", "Old", "--old {path}", "--old={ms} {path}"));

		viewModel.Save();

		GetValues(model).ShouldBe((@"C:\Tools\new.exe", "New", "--new {path}", "--new={seconds} {path}"));
	}

	/// <summary>
	/// 前後の空白と、エクスプローラーの「パスのコピー」で付く引用符は、保存するときに取り除くことを検証します。
	/// </summary>
	[Fact]
	public void Save_TrimsSpacesAndQuotes() {
		var model = CreateModel(MediaType.Video);
		using var viewModel = this.CreateViewModel(model);
		viewModel.Path.Value = " \"C:\\Program Files\\Tool\\tool.exe\" ";
		viewModel.Name.Value = " Tool ";
		viewModel.Args.Value = " {path} ";

		viewModel.Save();

		GetValues(model).ShouldBe((@"C:\Program Files\Tool\tool.exe", "Tool", "{path}", string.Empty));
	}

	/// <summary>
	/// 以前の設定で値が <c>null</c> の項目は、空欄のまま保存しても書き換えないことを検証します。
	/// </summary>
	[Fact]
	public void Save_KeepsNullWhenLeftEmpty() {
		var model = this.Register(CreateModel(MediaType.Image, null, "Tool", null));
		using var viewModel = this.CreateViewModel(model);
		(viewModel.Path.Value, viewModel.Args.Value).ShouldBe((string.Empty, string.Empty));

		viewModel.Save();

		model.Path.Value.ShouldBeNull();
		model.Args.Value.ShouldBeNull();
	}

	/// <summary>
	/// 位置指定の引数を使わない種別では、前に保存された位置指定の引数を変えず、保存の妨げにもしないことを検証します。
	/// </summary>
	[Fact]
	public void PositionArgs_WhenNotSupported_AreIgnoredAndKept() {
		var model = this.Register(CreateModel(MediaType.Image, @"C:\Tools\tool.exe", "Tool", positionArgs: "--start={seconds}"));
		using var viewModel = this.CreateViewModel(model);

		viewModel.IsPositionArgsMissingPath.Value.ShouldBeFalse();
		viewModel.IsDetailsExpanded.Value.ShouldBeFalse();
		viewModel.CanSave.Value.ShouldBeTrue();

		viewModel.Save();

		model.PositionArgs.Value.ShouldBe("--start={seconds}");
	}

	/// <summary>
	/// まだ登録していない設定では追加の題名に、登録済みの設定では編集の題名になることを検証します。
	/// </summary>
	[Fact]
	public void Title_TellsAddFromEdit() {
		using var add = this.CreateViewModel(CreateModel(MediaType.Video));
		using var edit = this.CreateViewModel(this.Register(CreateModel(MediaType.Video)));

		add.Title.ShouldBe("ExecutionProgramDialog_AddTitleFormat");
		edit.Title.ShouldBe("ExecutionProgramDialog_EditTitleFormat");
	}

	/// <summary>
	/// 新しく追加するときは、実行ファイルのパスを入れるまで保存できないことを検証します。
	/// </summary>
	[Fact]
	public void CanSave_NewProgram_RequiresPath() {
		using var viewModel = this.CreateViewModel(CreateModel(MediaType.Video));
		viewModel.CanSave.Value.ShouldBeFalse();
		viewModel.ShowsEmptyPathNote.Value.ShouldBeFalse();

		viewModel.Path.Value = " \"\" ";
		viewModel.CanSave.Value.ShouldBeFalse();

		viewModel.Path.Value = @"C:\Tools\tool.exe";
		viewModel.CanSave.Value.ShouldBeTrue();
	}

	/// <summary>
	/// パスのない以前の設定は、空のままでも保存でき、空のときの動作の説明を出すことを検証します。
	/// パスのある設定は、空にすると保存できなくなります。
	/// </summary>
	[Fact]
	public void CanSave_RegisteredProgram_AllowsEmptyPathOnlyWhenItWasEmpty() {
		using var withoutPath = this.CreateViewModel(this.Register(CreateModel(MediaType.Video, null, "Associated")));
		(withoutPath.CanSave.Value, withoutPath.ShowsEmptyPathNote.Value).ShouldBe((true, true));
		withoutPath.Path.Value = @"C:\Tools\tool.exe";
		(withoutPath.CanSave.Value, withoutPath.ShowsEmptyPathNote.Value).ShouldBe((true, false));

		using var withPath = this.CreateViewModel(this.Register(CreateModel(MediaType.Video, @"C:\Tools\tool.exe", "Tool")));
		withPath.Path.Value = string.Empty;
		(withPath.CanSave.Value, withPath.ShowsEmptyPathNote.Value).ShouldBe((false, false));
	}

	/// <summary>
	/// 起動引数が設定されているのに <c>{path}</c> がない場合だけエラーになって保存できず、書き換えると追従することを検証します。
	/// 空欄の場合はパスが自動的に渡されるため、エラーにしません。
	/// </summary>
	[Fact]
	public void IsArgsMissingPath_FollowsArgsAndBlocksSave() {
		using var viewModel = this.CreateViewModel(CreateModel(MediaType.Video, @"C:\Tools\tool.exe", args: "--fullscreen"));
		(viewModel.IsArgsMissingPath.Value, viewModel.CanSave.Value).ShouldBe((true, false));

		viewModel.Args.Value = "--fullscreen {path}";
		(viewModel.IsArgsMissingPath.Value, viewModel.CanSave.Value).ShouldBe((false, true));

		viewModel.Args.Value = string.Empty;
		(viewModel.IsArgsMissingPath.Value, viewModel.CanSave.Value).ShouldBe((false, true));
	}

	/// <summary>
	/// 位置指定の引数も、設定されているのに <c>{path}</c> がない場合だけエラーになって保存できないことを検証します。
	/// </summary>
	[Fact]
	public void IsPositionArgsMissingPath_FollowsPositionArgsAndBlocksSave() {
		using var viewModel = this.CreateViewModel(CreateModel(MediaType.Video, @"C:\Tools\tool.exe"));
		(viewModel.IsPositionArgsMissingPath.Value, viewModel.CanSave.Value).ShouldBe((false, true));

		viewModel.PositionArgs.Value = "--start={seconds}";
		(viewModel.IsPositionArgsMissingPath.Value, viewModel.CanSave.Value).ShouldBe((true, false));

		viewModel.PositionArgs.Value = "--start={seconds} {path}";
		(viewModel.IsPositionArgsMissingPath.Value, viewModel.CanSave.Value).ShouldBe((false, true));
	}

	/// <summary>
	/// 詳細設定は、引数が設定されている場合だけ初めから開くことを検証します。
	/// </summary>
	/// <param name="args">起動引数。</param>
	/// <param name="positionArgs">位置指定の引数。</param>
	/// <param name="expected">初めから開くかどうか。</param>
	[Theory]
	[InlineData(null, "", false)]
	[InlineData("", " ", false)]
	[InlineData("{path}", "", true)]
	[InlineData(null, "--start={seconds} {path}", true)]
	public void IsDetailsExpanded_OnlyWhenArgsAreSet(string? args, string positionArgs, bool expected) {
		using var viewModel = this.CreateViewModel(CreateModel(MediaType.Video, @"C:\Tools\tool.exe", "Tool", args, positionArgs));

		viewModel.IsDetailsExpanded.Value.ShouldBe(expected);
	}

	/// <summary>
	/// 詳細設定を閉じている間だけ、引数の誤りを外に案内することを検証します。
	/// </summary>
	[Fact]
	public void HasHiddenArgsError_OnlyWhileDetailsAreClosed() {
		using var viewModel = this.CreateViewModel(CreateModel(MediaType.Video, @"C:\Tools\tool.exe", args: "--fullscreen"));
		viewModel.HasHiddenArgsError.Value.ShouldBeFalse();

		viewModel.IsDetailsExpanded.Value = false;
		viewModel.HasHiddenArgsError.Value.ShouldBeTrue();

		viewModel.Args.Value = "--fullscreen {path}";
		viewModel.HasHiddenArgsError.Value.ShouldBeFalse();

		viewModel.PositionArgs.Value = "--start={seconds}";
		viewModel.HasHiddenArgsError.Value.ShouldBeTrue();
	}

	/// <summary>
	/// 位置指定の引数と、その中で案内するプレースホルダーが、動画・PDF・アーカイブだけにあることを検証します。
	/// </summary>
	/// <param name="mediaType">メディア種別。</param>
	/// <param name="expected">位置指定の引数で案内するプレースホルダー。</param>
	[Theory]
	[InlineData(MediaType.Video, "{seconds},{ms},{time},{path}")]
	[InlineData(MediaType.Pdf, "{page},{path}")]
	[InlineData(MediaType.Archive, "{page},{path}")]
	[InlineData(MediaType.Image, null)]
	[InlineData(MediaType.FolderGroup, null)]
	public void Placeholders_DependOnMediaType(MediaType mediaType, string? expected) {
		using var viewModel = this.CreateViewModel(CreateModel(mediaType));

		viewModel.ArgsPlaceholders.Select(x => x.Text).ShouldBe(["{path}", "{dir}", "{name}", "{namenoext}", "{ext}"]);
		viewModel.SupportsPositionArgs.ShouldBe(expected is not null);
		viewModel.PositionArgsPlaceholders.Select(x => x.Text).ShouldBe(expected?.Split(',') ?? []);
	}

	/// <summary>
	/// プレビューが、見本のファイルで置き換えたコマンドになり、入力に合わせて変わることを検証します。
	/// 起動引数が空欄なら、実際の動作と同じようにパスだけを渡します。
	/// </summary>
	[Fact]
	public void Previews_FollowInputs() {
		using var viewModel = this.CreateViewModel(CreateModel(MediaType.Video));
		var samplePath = ExecutionArgumentGuide.GetSamplePath(MediaType.Video);
		viewModel.ArgsPreview.Value.ShouldBe($"program.exe \"{samplePath}\"");
		viewModel.PositionArgsPreview.Value.ShouldBeEmpty();

		viewModel.Path.Value = "\"C:\\Program Files\\Tool\\tool.exe\"";
		viewModel.Args.Value = "--fullscreen {path}";
		viewModel.PositionArgs.Value = "--start={seconds} {path}";

		viewModel.ArgsPreview.Value.ShouldBe($"\"C:\\Program Files\\Tool\\tool.exe\" --fullscreen \"{samplePath}\"");
		viewModel.PositionArgsPreview.Value.ShouldBe($"\"C:\\Program Files\\Tool\\tool.exe\" --start=83.5 \"{samplePath}\"");

		viewModel.Args.Value = "--fullscreen";
		viewModel.PositionArgs.Value = "--start={seconds}";

		viewModel.ArgsPreview.Value.ShouldBeEmpty();
		viewModel.PositionArgsPreview.Value.ShouldBeEmpty();
	}

	/// <summary>
	/// 代表的なアプリの引数を入れると、その組み合わせにない欄は変えずに、保存できる内容になることを検証します。
	/// </summary>
	/// <param name="mediaType">メディア種別。</param>
	[Theory]
	[InlineData(MediaType.Image)]
	[InlineData(MediaType.Video)]
	[InlineData(MediaType.Pdf)]
	[InlineData(MediaType.Archive)]
	public void ApplyPreset_FillsOnlyItsArgs(MediaType mediaType) {
		using var viewModel = this.CreateViewModel(CreateModel(mediaType, @"C:\Tools\tool.exe"));
		viewModel.HasPresets.ShouldBeTrue();

		foreach (var preset in viewModel.Presets) {
			viewModel.Args.Value = "--kept {path}";
			viewModel.PositionArgs.Value = "--kept {path}";

			viewModel.ApplyPreset(preset);

			viewModel.Args.Value.ShouldBe(preset.Args ?? "--kept {path}");
			viewModel.PositionArgs.Value.ShouldBe(preset.PositionArgs ?? "--kept {path}");
			viewModel.CanSave.Value.ShouldBeTrue(preset.Label);
		}
	}

	/// <summary>
	/// プレースホルダーが、選択範囲と置き換わってカーソルの位置に入り、前後の文字とくっつくときだけ空白を挟むことを検証します。
	/// </summary>
	/// <param name="text">入力欄の文字列。</param>
	/// <param name="selectionStart">選択範囲の先頭。</param>
	/// <param name="selectionLength">選択範囲の長さ。</param>
	/// <param name="expected">期待する結果。<c>|</c> はカーソルの位置。</param>
	[Theory]
	[InlineData("", 0, 0, "{path}|")]
	[InlineData("--fullscreen ", 13, 0, "--fullscreen {path}|")]
	[InlineData("--fullscreen", 12, 0, "--fullscreen {path}|")]
	[InlineData("--file=", 7, 0, "--file={path}|")]
	[InlineData("\"\"", 1, 0, "\"{path}|\"")]
	[InlineData("--fullscreen", 0, 0, "{path}| --fullscreen")]
	[InlineData("{seconds}{ms}", 9, 0, "{seconds} {path}| {ms}")]
	[InlineData("-a OLD -b", 3, 3, "-a {path}| -b")]
	[InlineData("-a", 99, 99, "-a {path}|")]
	public void InsertPlaceholder_InsertsAtCaret(string text, int selectionStart, int selectionLength, string expected) {
		var (result, caretIndex) = DefaultExecutionProgramConfigViewModel.InsertPlaceholder(text, selectionStart, selectionLength, "{path}");

		result.Insert(caretIndex, "|").ShouldBe(expected);
	}

	/// <summary>
	/// 実行ファイルを選ぶと、フォルダグループも含めて、空の表示名にファイル名（拡張子なし）が入ることを検証します。
	/// </summary>
	/// <param name="mediaType">メディア種別。</param>
	[Theory]
	[InlineData(MediaType.Video)]
	[InlineData(MediaType.FolderGroup)]
	public async Task BrowseFileCommand_SetsPathAndFillsEmptyName(MediaType mediaType) {
		var selectedPath = Path.Combine("tools", "vlc", "vlc.exe");
		var tcs = new TaskCompletionSource<string?>(TaskCreationOptions.RunContinuationsAsynchronously);
		this._filePicker.Setup(x => x.PickFileAsync(It.IsAny<IReadOnlyList<string>>(), null))
			.Returns(tcs.Task);
		var model = CreateModel(mediaType);
		using var viewModel = this.CreateViewModel(model);

		// 名前はパスのあとに入るため、名前が入るまで待つ
		var nameUpdated = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
		using var subscription = viewModel.Name.Subscribe(value => {
			if (!string.IsNullOrEmpty(value)) {
				nameUpdated.TrySetResult();
			}
		});

		viewModel.BrowseFileCommand.Execute(Unit.Default);
		tcs.SetResult(selectedPath);
		await nameUpdated.Task.WaitAsync(TestTimeouts.Wait);

		(viewModel.Path.Value, viewModel.Name.Value).ShouldBe((selectedPath, "vlc"));
		model.Name.Value.ShouldBeEmpty();
	}

	/// <summary>
	/// 既に表示名が入力されている場合はファイル選択後も名前を上書きせず、キャンセル時は既存値を保持することを検証します。
	/// </summary>
	[Fact]
	public async Task BrowseFileCommand_PreservesExistingNameAndHandlesCancel() {
		var selectedPath = Path.Combine("tools", "mpv", "mpv.exe");
		var firstPick = new TaskCompletionSource<string?>(TaskCreationOptions.RunContinuationsAsynchronously);
		var secondPick = new TaskCompletionSource<string?>(TaskCreationOptions.RunContinuationsAsynchronously);
		var callCount = 0;
		this._filePicker.Setup(x => x.PickFileAsync(It.IsAny<IReadOnlyList<string>>(), null))
			.Returns(() => Interlocked.Increment(ref callCount) == 1 ? firstPick.Task : secondPick.Task);
		using var viewModel = this.CreateViewModel(CreateModel(MediaType.Video, name: "Custom Player"));

		var pathUpdated = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
		using var subscription = viewModel.Path.Subscribe(value => {
			if (!string.IsNullOrEmpty(value)) {
				pathUpdated.TrySetResult(value);
			}
		});

		viewModel.BrowseFileCommand.Execute(Unit.Default);
		firstPick.SetResult(selectedPath);
		await pathUpdated.Task.WaitAsync(TestTimeouts.Wait);

		(viewModel.Path.Value, viewModel.Name.Value).ShouldBe((selectedPath, "Custom Player"));

		viewModel.BrowseFileCommand.Execute(Unit.Default);
		secondPick.SetResult(null);
		await secondPick.Task.WaitAsync(TestTimeouts.Wait);

		(viewModel.Path.Value, viewModel.Name.Value).ShouldBe((selectedPath, "Custom Player"));
	}

	/// <summary>
	/// 編集する設定を作ります。
	/// </summary>
	/// <param name="mediaType">メディア種別。</param>
	/// <param name="path">実行ファイルのパス。</param>
	/// <param name="name">表示名。</param>
	/// <param name="args">起動引数。</param>
	/// <param name="positionArgs">位置指定の引数。</param>
	/// <returns>設定。</returns>
	private static DefaultExecutionProgramObjectModel CreateModel(MediaType mediaType, string? path = null, string name = "", string? args = null, string positionArgs = "") {
		var model = new DefaultExecutionProgramObjectModel { MediaType = mediaType };
		model.Path.Value = path!;
		model.Name.Value = name;
		model.Args.Value = args!;
		model.PositionArgs.Value = positionArgs;
		return model;
	}

	/// <summary>
	/// 設定に保存する値をまとめて返します。
	/// </summary>
	/// <param name="model">設定。</param>
	/// <returns>パス・表示名・起動引数・位置指定の引数。</returns>
	private static (string Path, string Name, string Args, string PositionArgs) GetValues(DefaultExecutionProgramObjectModel model) {
		return (model.Path.Value, model.Name.Value, model.Args.Value, model.PositionArgs.Value);
	}

	/// <summary>
	/// 設定を登録済みにします。
	/// </summary>
	/// <param name="model">登録する設定。</param>
	/// <returns>渡した設定。</returns>
	private DefaultExecutionProgramObjectModel Register(DefaultExecutionProgramObjectModel model) {
		this._executionConfig.ExecutionPrograms.Add(model);
		return model;
	}

	/// <summary>
	/// 設定を読み込んだ ViewModel を作ります。
	/// </summary>
	/// <param name="model">編集する設定。</param>
	/// <returns>ViewModel。</returns>
	private DefaultExecutionProgramConfigViewModel CreateViewModel(DefaultExecutionProgramObjectModel model) {
		var viewModel = new DefaultExecutionProgramConfigViewModel(this._executionConfig, this._filePicker.Object, new StubStringProvider());
		viewModel.Initialize(model);
		return viewModel;
	}
}