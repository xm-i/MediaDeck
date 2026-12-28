using MediaDeck.Composition.Interfaces;
using MediaDeck.Composition.Interfaces.MediaItemTypes;
using MediaDeck.Composition.Stores.Config.Model;
using MediaDeck.Composition.Stores.Config.Model.Objects;
using MediaDeck.Core.Models.Files;
using MediaDeck.Core.Models.FolderManager;
using MediaDeck.Core.Models.NotificationDispatcher;
using MediaDeck.Core.Stores.Config;
using MediaDeck.ViewModels.FolderManager;

using Microsoft.Extensions.Logging;

using Moq;

using Shouldly;

namespace MediaDeck.Core.Tests.ViewModels;

/// <summary>
/// <see cref="FolderManagerViewModel"/> の単体テスト。
/// </summary>
public sealed class FolderManagerViewModelTests : IDisposable {
	private readonly SynchronizationContext? _previousSyncContext;

	/// <summary>
	/// <see cref="FolderManagerViewModelTests"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	public FolderManagerViewModelTests() {
		this._previousSyncContext = SynchronizationContext.Current;
		SynchronizationContext.SetSynchronizationContext(new InlineSynchronizationContext());
	}

	/// <summary>
	/// テスト終了時に同期コンテキストを元の状態へ復元します。
	/// </summary>
	public void Dispose() {
		SynchronizationContext.SetSynchronizationContext(this._previousSyncContext);
	}

	/// <summary>
	/// 登録フォルダーがある場合、画面を開いた時点で先頭のフォルダーが選択されていることを確認します。
	/// </summary>
	[Fact]
	public void Constructor_WithFolders_SelectsFirstFolder() {
		using var vm = CreateViewModel("/test/first", "/test/second");

		vm.SelectedFolder.Value.ShouldNotBeNull();
		vm.SelectedFolder.Value.FolderPath.ShouldBe("/test/first");
		// 一覧の項目と別のインスタンスだと、画面の一覧で選択状態にならない
		vm.SelectedFolder.Value.ShouldBeSameAs(vm.Folders.First());
		vm.ShowEmptyMessage.Value.ShouldBeFalse();
		vm.ShowSelectFolderMessage.Value.ShouldBeFalse();
	}

	/// <summary>
	/// 登録フォルダーがない場合は何も選択せず、フォルダーの登録を促すメッセージを表示することを確認します。
	/// </summary>
	[Fact]
	public void Constructor_WithoutFolders_SelectsNothingAndShowsEmptyMessage() {
		using var vm = CreateViewModel();

		vm.SelectedFolder.Value.ShouldBeNull();
		vm.ShowEmptyMessage.Value.ShouldBeTrue();
		vm.ShowSelectFolderMessage.Value.ShouldBeFalse();
	}

	/// <summary>
	/// 指定したフォルダーが登録済みの状態で、テスト対象の ViewModel を作成します。
	/// </summary>
	/// <param name="folderPaths">登録済みにするフォルダーのパス</param>
	/// <returns>テスト対象の ViewModel</returns>
	private static FolderManagerViewModel CreateViewModel(params string[] folderPaths) {
		var config = new FolderManagerConfigModel();
		foreach (var folderPath in folderPaths) {
			config.Folders.Add(new FolderModel { FolderPath = folderPath });
		}
		var mediaItemTypeService = new Mock<IMediaItemTypeService>();
		mediaItemTypeService.Setup(x => x.CreateMediaItemOperators()).Returns([]);
		var fileRegistrar = new FileRegistrar(TestConfigModelFactory.Create(), new Mock<ILogger<FileRegistrar>>().Object, mediaItemTypeService.Object);
		var model = new FolderManagerModel(fileRegistrar, config, new Mock<IConfigStore>().Object, new AppNotificationDispatcher(), new Mock<IStringProvider>().Object);
		return new FolderManagerViewModel(model, new StubStringProvider());
	}

	/// <summary>
	/// UI スレッドへの同期を即時に実行する同期コンテキスト。
	/// </summary>
	private sealed class InlineSynchronizationContext : SynchronizationContext {
		/// <inheritdoc />
		public override void Post(SendOrPostCallback d, object? state) {
			d(state);
		}

		/// <inheritdoc />
		public override void Send(SendOrPostCallback d, object? state) {
			d(state);
		}
	}

	/// <summary>
	/// 除外するフォルダーを追加すると相対パスで一覧に出て、追加できないときは理由が表示され、一覧から除外をやめられることを確認します。
	/// </summary>
	[Fact]
	public void ExcludedFolders_CanBeAddedAndRemoved() {
		var root = Path.Combine(Path.GetTempPath(), "MD_Root");
		using var vm = CreateViewModel(root);
		var folder = vm.SelectedFolder.Value.ShouldNotBeNull();
		folder.IncludeSubfolders.Value.ShouldBeTrue();

		folder.AddExcludedFoldersCommand.Execute([root]);
		folder.ExcludedFolders.ShouldBeEmpty();
		folder.ExcludedFolderErrorMessage.Value.ShouldNotBeEmpty();

		folder.AddExcludedFoldersCommand.Execute([Path.Combine(root, "A", "B"), Path.Combine(root, "C")]);
		folder.ExcludedFolderErrorMessage.Value.ShouldBeEmpty();
		folder.ExcludedFolders.Select(x => x.DisplayPath).ShouldBe([Path.Combine("A", "B"), "C"]);

		// 選んだものがすべて除外済みのときだけ、そのことを伝える
		folder.AddExcludedFoldersCommand.Execute([Path.Combine(root, "C")]);
		folder.ExcludedFolderErrorMessage.Value.ShouldNotBeEmpty();

		folder.ExcludedFolders.First().RemoveCommand.Execute(R3.Unit.Default);
		folder.ExcludedFolders.Select(x => x.DisplayPath).ShouldBe(["C"]);
		folder.GetModel().ExcludedFolders.ShouldBe([Path.Combine(root, "C")]);
		folder.ExcludedFolderErrorMessage.Value.ShouldBeEmpty();
	}
}