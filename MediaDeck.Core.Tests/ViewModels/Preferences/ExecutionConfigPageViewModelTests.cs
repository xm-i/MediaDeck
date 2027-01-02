using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces.MediaItemTypes;
using MediaDeck.Composition.Interfaces.MediaItemTypes.Models;
using MediaDeck.Composition.Interfaces.MediaItemTypes.ViewModels;
using MediaDeck.Composition.Interfaces.Services;
using MediaDeck.Composition.Stores.Config.Model;
using MediaDeck.MediaItemTypes.Base.Models;
using MediaDeck.MediaItemTypes.Base.ViewModels;
using MediaDeck.ViewModels.Preferences.Config;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using R3;
using Shouldly;

namespace MediaDeck.Core.Tests.ViewModels.Preferences;

/// <summary>
/// <see cref="ExecutionConfigPageViewModel"/> と、メディア種別ごとの <see cref="ExecutionMediaTypeViewModel"/> のテストです。
/// </summary>
public sealed class ExecutionConfigPageViewModelTests : IDisposable {
	private const string _mediaDeckName = "Viewer_ContextOpenInMediaDeck";

	private readonly ServiceProvider _serviceProvider;
	private readonly IMediaItemTypeService _mediaItemTypeService;
	private readonly ExecutionConfigModel _config;

	/// <summary>
	/// 設定モデルと、ダイアログの ViewModel を作るサービスを用意します。
	/// </summary>
	public ExecutionConfigPageViewModelTests() {
		var provider = new Mock<IMediaItemTypeProvider>();
		provider.Setup(x => x.CanPassStartPosition(It.IsAny<IExecutionProgramObjectModel>()))
			.Returns<IExecutionProgramObjectModel>(x => x is DefaultExecutionProgramObjectModel { HasPositionArgs: true });
		var service = new Mock<IMediaItemTypeService>();
		service.Setup(x => x.CreateExecutionProgramObjectModel(It.IsAny<MediaType>()))
			.Returns<MediaType>(x => new DefaultExecutionProgramObjectModel { MediaType = x });
		service.Setup(x => x.CreateExecutionConfigViewModel(It.IsAny<IExecutionProgramObjectModel>()))
			.Returns<IExecutionProgramObjectModel>(x => {
				var viewModel = new DefaultExecutionProgramConfigViewModel(this._config!, new Mock<IFilePickerService>().Object, new StubStringProvider());
				viewModel.Initialize((DefaultExecutionProgramObjectModel)x);
				return viewModel;
			});
		service.Setup(x => x.GetMediaItemTypeProvider(It.IsAny<MediaType>())).Returns(provider.Object);
		this._mediaItemTypeService = service.Object;
		this._serviceProvider = new ServiceCollection()
			.AddSingleton(this._mediaItemTypeService)
			.BuildServiceProvider();
		this._config = new ExecutionConfigModel(this._serviceProvider);
	}

	/// <inheritdoc />
	public void Dispose() {
		this._serviceProvider.Dispose();
	}

	/// <summary>
	/// 不明を除くすべてのメディア種別が並び、ページを開いただけでは設定が変わらないことを検証します。
	/// </summary>
	[Fact]
	public void MediaTypes_ListsAllExceptUnknownWithoutChangingConfig() {
		using var viewModel = this.CreatePage();

		viewModel.MediaTypes.Select(x => x.MediaType).ShouldBe([MediaType.Image, MediaType.Video, MediaType.Pdf, MediaType.Archive, MediaType.FolderGroup], ignoreOrder: true);
		foreach (var mediaType in viewModel.MediaTypes) {
			mediaType.HasPrograms.Value.ShouldBeFalse();
			mediaType.SelectedOpenMethod.Value!.DisplayName.Value.ShouldBe(_mediaDeckName);
		}
		this._config.ExecutionPrograms.ShouldBeEmpty();
	}

	/// <summary>
	/// 以前の設定を開くと、外部プログラムだけが行に並び、既定の開き方には実際にダブルクリックで開くものが出ることを検証します。
	/// 開いただけでは、設定を書き換えません。
	/// </summary>
	/// <param name="defaultName">既定の印を付けるもの。付けない場合は <c>null</c>。</param>
	/// <param name="expected">既定の開き方に出る名前。</param>
	[Theory]
	[InlineData("a", "a")]
	[InlineData("b", "b")]
	[InlineData("MediaDeck", _mediaDeckName)]
	[InlineData(null, "a")]
	public void ExistingConfig_ShowsActualDefault(string? defaultName, string expected) {
		IExecutionProgramObjectModel[] programs = [
			CreateProgram("a", defaultName == "a"),
			CreateProgram("MediaDeck", defaultName == "MediaDeck", ExecutionType.Internal),
			CreateProgram("b", defaultName == "b", positionArgs: "--start={seconds} {path}"),
		];
		this._config.ExecutionPrograms.AddRange(programs);
		using var page = this.CreatePage();
		var video = GetVideo(page);

		video.Programs.Select(x => x.DisplayName.Value).ShouldBe(["a", "b"]);
		video.Programs.Select(x => x.IsDefault.Value).ShouldBe([expected == "a", expected == "b"]);
		video.Programs.Select(x => x.SupportsStartPosition.Value).ShouldBe([false, true]);
		video.OpenMethods.Select(x => x.DisplayName.Value).ShouldBe([_mediaDeckName, "a", "b"]);
		video.SelectedOpenMethod.Value!.DisplayName.Value.ShouldBe(expected);
		this._config.ExecutionPrograms.ShouldBe(programs);
		programs.Select(x => x.IsDefault.Value).ShouldBe([defaultName == "a", defaultName == "MediaDeck", defaultName == "b"]);
	}

	/// <summary>
	/// 名前のない設定はファイル名で、名前もパスもない設定は右クリックメニューと同じ名前と、関連付けで開く説明で出すことを検証します。
	/// </summary>
	[Fact]
	public void ExistingConfig_WithoutNameOrPath_ShowsFallbackTexts() {
		var withoutPath = CreateProgram(string.Empty);
		withoutPath.Path.Value = null!;
		this._config.ExecutionPrograms.AddRange([CreateProgram(string.Empty), withoutPath]);
		using var page = this.CreatePage();

		GetVideo(page).Programs.Select(x => (x.DisplayName.Value, x.PathText.Value))
			.ShouldBe([("tool.exe", "tool.exe"), ("Execution_WindowsDefaultApp", "Execution_AssociatedAppPath")]);
	}

	/// <summary>
	/// 追加のダイアログをキャンセルすると、設定も一覧も変わらないことを検証します。
	/// </summary>
	[Fact]
	public async Task AddProgramAsync_Canceled_ChangesNothing() {
		using var page = this.CreatePage();
		var video = GetVideo(page);

		await video.AddProgramAsync(x => Edit(x, "a", save: false));

		video.HasPrograms.Value.ShouldBeFalse();
		video.OpenMethods.ShouldHaveSingleItem();
		this._config.ExecutionPrograms.ShouldBeEmpty();
	}

	/// <summary>
	/// 追加のダイアログで保存すると、その種別の行と選択肢に加わり、既定の開き方は MediaDeck のままであることを検証します。
	/// </summary>
	[Fact]
	public async Task AddProgramAsync_Saved_AddsRowAndKeepsMediaDeckAsDefault() {
		using var page = this.CreatePage();
		var video = GetVideo(page);

		await video.AddProgramAsync(x => Edit(x, "a", save: true));

		var row = video.Programs.ShouldHaveSingleItem();
		(row.DisplayName.Value, row.PathText.Value, row.IsDefault.Value).ShouldBe(("a", "a.exe", false));
		video.HasPrograms.Value.ShouldBeTrue();
		video.OpenMethods.Select(x => x.DisplayName.Value).ShouldBe([_mediaDeckName, "a"]);
		video.SelectedOpenMethod.Value!.DisplayName.Value.ShouldBe(_mediaDeckName);
		this._config.GetDefaultProgram(MediaType.Video)!.ExecutionType.Value.ShouldBe(ExecutionType.Internal);
		page.MediaTypes.Where(x => x != video).ShouldAllBe(x => !x.HasPrograms.Value);
	}

	/// <summary>
	/// 「Windows の既定のアプリ」を選んで追加すると、パスのない外部プログラムとして登録され、既定の開き方にも選べることを検証します。
	/// </summary>
	[Fact]
	public async Task AddProgramAsync_WindowsDefaultApp_AddsProgramWithoutPath() {
		using var page = this.CreatePage();
		var video = GetVideo(page);

		await video.AddProgramAsync(x => {
			var dialog = x.ShouldBeOfType<DefaultExecutionProgramConfigViewModel>();
			dialog.SelectedTarget.Value = dialog.Targets.Single(target => target.UsesWindowsDefaultApp);
			return Task.FromResult(dialog.CanSave.Value);
		});

		var row = video.Programs.ShouldHaveSingleItem();
		(row.DisplayName.Value, row.PathText.Value, row.SupportsStartPosition.Value).ShouldBe(("Execution_WindowsDefaultApp", "Execution_AssociatedAppPath", false));
		var program = row.Model.ShouldBeOfType<DefaultExecutionProgramObjectModel>();
		(program.ExecutionType.Value, program.HasPath, program.IsDefault.Value).ShouldBe((ExecutionType.External, false, false));

		video.SelectedOpenMethod.Value = row;

		this._config.GetDefaultProgram(MediaType.Video).ShouldBeSameAs(program);
	}

	/// <summary>
	/// 編集のダイアログは、キャンセルすると何も変えず、保存すると行と選択肢の表示も変わることを検証します。
	/// </summary>
	[Fact]
	public async Task EditAsync_ChangesOnlyWhenSaved() {
		var program = CreateProgram("a", isDefault: true);
		this._config.ExecutionPrograms.Add(program);
		using var page = this.CreatePage();
		var video = GetVideo(page);
		var row = video.Programs.ShouldHaveSingleItem();

		await row.EditAsync(x => Edit(x, "b", save: false));
		(program.Name.Value, row.DisplayName.Value).ShouldBe(("a", "a"));

		await row.EditAsync(x => Edit(x, "b", save: true));
		(program.Name.Value, row.DisplayName.Value, row.PathText.Value, row.SupportsStartPosition.Value).ShouldBe(("b", "b", "b.exe", true));
		video.SelectedOpenMethod.Value.ShouldBeSameAs(row);
		this._config.ExecutionPrograms.ShouldBe([program]);
	}

	/// <summary>
	/// 既定の開き方を選ぶと、設定と行のバッジに反映されることを検証します。
	/// </summary>
	[Fact]
	public void SelectedOpenMethod_ChangesDefault() {
		var program = CreateProgram("a", isDefault: true);
		this._config.ExecutionPrograms.Add(program);
		using var page = this.CreatePage();
		var video = GetVideo(page);

		video.SelectedOpenMethod.Value = video.OpenMethods.First();

		this._config.GetDefaultProgram(MediaType.Video)!.ExecutionType.Value.ShouldBe(ExecutionType.Internal);
		(program.IsDefault.Value, video.Programs.First().IsDefault.Value).ShouldBe((false, false));

		video.SelectedOpenMethod.Value = video.Programs.First();

		this._config.GetDefaultProgram(MediaType.Video).ShouldBeSameAs(program);
		(program.IsDefault.Value, video.Programs.First().IsDefault.Value).ShouldBe((true, true));
	}

	/// <summary>
	/// 画面が選択を外しただけ（<c>null</c>）のときは、設定を変えないことを検証します。
	/// </summary>
	[Fact]
	public void SelectedOpenMethod_Null_KeepsConfig() {
		var program = CreateProgram("a", isDefault: true);
		this._config.ExecutionPrograms.Add(program);
		using var page = this.CreatePage();

		GetVideo(page).SelectedOpenMethod.Value = null;

		this._config.ExecutionPrograms.ShouldBe([program]);
		program.IsDefault.Value.ShouldBeTrue();
	}

	/// <summary>
	/// 既定の外部プログラムを削除すると、ほかの外部プログラムが残っていても、既定の開き方が MediaDeck に戻ることを検証します。
	/// </summary>
	[Fact]
	public void RemoveCommand_Default_ReturnsToMediaDeck() {
		this._config.ExecutionPrograms.AddRange([CreateProgram("a", isDefault: true), CreateProgram("b")]);
		using var page = this.CreatePage();
		var video = GetVideo(page);

		video.Programs.First().RemoveCommand.Execute(Unit.Default);

		video.Programs.Select(x => (x.DisplayName.Value, x.IsDefault.Value)).ShouldBe([("b", false)]);
		video.OpenMethods.Select(x => x.DisplayName.Value).ShouldBe([_mediaDeckName, "b"]);
		video.SelectedOpenMethod.Value!.DisplayName.Value.ShouldBe(_mediaDeckName);
		this._config.GetDefaultProgram(MediaType.Video)!.ExecutionType.Value.ShouldBe(ExecutionType.Internal);

		video.Programs.First().RemoveCommand.Execute(Unit.Default);

		video.HasPrograms.Value.ShouldBeFalse();
		video.SelectedOpenMethod.Value!.DisplayName.Value.ShouldBe(_mediaDeckName);
	}

	/// <summary>
	/// ダイアログを開いている間に設定画面が閉じられた場合は、保存を押していても設定を変えないことを検証します。
	/// </summary>
	[Fact]
	public async Task AddProgramAsync_PageDisposedWhileDialogIsOpen_ChangesNothing() {
		var page = this.CreatePage();
		var video = GetVideo(page);

		await video.AddProgramAsync(x => {
			page.Dispose();
			return Edit(x, "a", save: true);
		});

		this._config.ExecutionPrograms.ShouldBeEmpty();
	}

	/// <summary>
	/// ダイアログに入力して、保存かキャンセルを押す操作の代わりをします。
	/// </summary>
	/// <param name="viewModel">ダイアログの ViewModel。</param>
	/// <param name="name">入力する表示名。</param>
	/// <param name="save">保存を押すかどうか。</param>
	/// <returns>保存を押した場合は <c>true</c>。</returns>
	private static Task<bool> Edit(IExecutionProgramConfigViewModel viewModel, string name, bool save) {
		var dialog = viewModel.ShouldBeOfType<DefaultExecutionProgramConfigViewModel>();
		dialog.Path.Value = $"{name}.exe";
		dialog.Name.Value = name;
		dialog.PositionArgs.Value = "--start={seconds} {path}";
		return Task.FromResult(save);
	}

	/// <summary>
	/// 動画の設定を作ります。
	/// </summary>
	/// <param name="name">名前。</param>
	/// <param name="isDefault">既定の印を付けるかどうか。</param>
	/// <param name="executionType">実行方法。</param>
	/// <param name="positionArgs">位置指定の引数。</param>
	/// <returns>設定。</returns>
	private static DefaultExecutionProgramObjectModel CreateProgram(string name, bool isDefault = false, ExecutionType executionType = ExecutionType.External, string positionArgs = "") {
		var program = new DefaultExecutionProgramObjectModel { MediaType = MediaType.Video };
		program.Name.Value = name;
		program.Path.Value = "tool.exe";
		program.IsDefault.Value = isDefault;
		program.ExecutionType.Value = executionType;
		program.PositionArgs.Value = positionArgs;
		return program;
	}

	private static ExecutionMediaTypeViewModel GetVideo(ExecutionConfigPageViewModel page) {
		return page.MediaTypes.Single(x => x.MediaType == MediaType.Video);
	}

	private ExecutionConfigPageViewModel CreatePage() {
		return new(this._config, this._mediaItemTypeService, new StubStringProvider());
	}
}