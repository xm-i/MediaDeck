using MediaDeck.Common.Utilities;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces;
using MediaDeck.Composition.Interfaces.MediaItemTypes;
using MediaDeck.Composition.Interfaces.MediaItemTypes.Models;
using MediaDeck.Composition.Interfaces.Services;
using MediaDeck.Composition.Stores.Config.Model;
using MediaDeck.Core.Services;
using MediaDeck.MediaItemTypes.Base.Models;
using MediaDeck.MediaItemTypes.FolderGroup;
using MediaDeck.MediaItemTypes.FolderGroup.Models;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using Shouldly;

namespace MediaDeck.Core.Tests.MediaItemTypes;

/// <summary>
/// <see cref="BaseMediaItemModel"/> でファイルを開いたときの、閲覧履歴の記録のテスト。
/// </summary>
public sealed class BaseMediaItemModelExecuteTests {
	private readonly Mock<IMediaItemTypeProvider> _provider = new();
	private readonly Mock<IMediaViewHistoryService> _viewHistory = new();
	private readonly InternalViewerLauncher _launcher = new();

	/// <summary>
	/// 外部のアプリで開いたときは、開き方にかかわらず履歴に記録することを検証します。
	/// </summary>
	[Fact]
	public async Task ExecuteFileAsync_External_RecordsView() {
		using var model = this.CreateModel();
		var program = new DefaultExecutionProgramObjectModel();

		await model.ExecuteFileAsync();
		await model.ExecuteFileAsync(program);
		await model.ExecuteFileAsync(program, StartPosition.FromPage(2));

		this._viewHistory.Verify(x => x.Record(model, MediaViewSource.ExternalProgram), Times.Exactly(3));
	}

	/// <summary>
	/// MediaDeck の中で開いたとき（フォルダグループ）と、開くのに失敗したときは、記録しないことを検証します。
	/// </summary>
	[Fact]
	public async Task ExecuteFileAsync_InAppOrFailed_DoesNotRecord() {
		using var model = this.CreateModel();
		this._provider.Setup(x => x.OpensInApp(It.IsAny<IExecutionProgramObjectModel?>())).Returns(true);
		await model.ExecuteFileAsync();

		this._provider.Setup(x => x.OpensInApp(It.IsAny<IExecutionProgramObjectModel?>())).Returns(false);
		this._provider.Setup(x => x.ExecuteAsync(It.IsAny<string>(), It.IsAny<IServiceProvider>(), It.IsAny<IExecutionProgramObjectModel?>(), It.IsAny<StartPosition?>()))
			.ThrowsAsync(new FileNotFoundException());
		await Should.ThrowAsync<FileNotFoundException>(() => model.ExecuteFileAsync());

		this._viewHistory.VerifyNoOtherCalls();
	}

	/// <summary>
	/// 内部ビューアで開く設定のときは、外部のアプリを起動せず、見る前なので履歴にも記録しないことを検証します。
	/// </summary>
	[Fact]
	public async Task ExecuteFileAsync_InViewer_OpensWithoutLaunchingOrRecording() {
		using var model = this.CreateModel();
		this.SetupViewer(exists: true);
		var opened = new List<IMediaItemModel>();
		using var registration = this._launcher.Register(opened.Add);

		await model.ExecuteFileAsync();

		opened.ShouldHaveSingleItem().ShouldBeSameAs(model);
		this._provider.Verify(x => x.ExecuteAsync(It.IsAny<string>(), It.IsAny<IServiceProvider>(), It.IsAny<IExecutionProgramObjectModel?>(), It.IsAny<StartPosition?>()), Times.Never);
		this._viewHistory.VerifyNoOtherCalls();
	}

	/// <summary>
	/// 内部ビューアのない画面（重複の検出など）では、これまでどおり外部のアプリで開くことを検証します。
	/// </summary>
	[Fact]
	public async Task ExecuteFileAsync_InViewerWithoutViewer_FallsBackToExternal() {
		using var model = this.CreateModel();
		this.SetupViewer(exists: true);
		this._launcher.Register(_ => { }).Dispose();

		await model.ExecuteFileAsync();

		this._viewHistory.Verify(x => x.Record(model, MediaViewSource.ExternalProgram), Times.Once);
	}

	/// <summary>
	/// ファイルが見つからないときは内部ビューアを開かず、外部のアプリで開くときと同じ例外にすることを検証します。
	/// </summary>
	[Fact]
	public async Task ExecuteFileAsync_InViewerMissingFile_Throws() {
		using var model = this.CreateModel();
		this.SetupViewer(exists: false);
		var opened = new List<IMediaItemModel>();
		using var registration = this._launcher.Register(opened.Add);

		await Should.ThrowAsync<FileNotFoundException>(() => model.ExecuteFileAsync());

		opened.ShouldBeEmpty();
	}

	/// <summary>
	/// フォルダグループは、実行方法が「MediaDeck 内で開く」のときだけ、アプリの中で開くと判定することを検証します。
	/// </summary>
	/// <param name="executionType">実行方法</param>
	/// <param name="expected">期待する判定結果</param>
	[Theory]
	[InlineData(ExecutionType.Internal, true)]
	[InlineData(ExecutionType.External, false)]
	public async Task FolderGroup_OpensInApp_FollowsExecutionType(ExecutionType executionType, bool expected) {
		var services = new ServiceCollection();
		MediaDeck.Composition.DIRegistration.AddGeneratedServices(services);
		services.AddSingleton<IStringProvider, StubStringProvider>();
		await using var sp = services.BuildServiceProvider();
		var program = new FolderGroupExecutionProgramObjectModel();
		program.ExecutionType.Value = executionType;

		new FolderGroupMediaItemTypeProvider(sp.GetRequiredService<ConfigModel>(), sp).OpensInApp(program).ShouldBe(expected);
	}

	/// <summary>
	/// 内部ビューアで開く設定にします。
	/// </summary>
	/// <param name="exists">ファイルが存在するかどうか</param>
	private void SetupViewer(bool exists) {
		this._provider.Setup(x => x.OpensInViewer(It.IsAny<IExecutionProgramObjectModel?>())).Returns(true);
		this._provider.Setup(x => x.GetPathStatus(It.IsAny<string>())).Returns(new MediaItemPathStatus(exists, 0, default, default, default));
	}

	/// <summary>
	/// 開く処理と履歴の記録をモックにしたモデルを作ります。
	/// </summary>
	/// <returns>モデル</returns>
	private TestModel CreateModel() {
		var services = new ServiceCollection();
		services.AddSingleton<IStringProvider, StubStringProvider>();
		services.AddSingleton(this._viewHistory.Object);
		services.AddSingleton<IInternalViewerLauncher>(this._launcher);
		this._provider.Setup(x => x.ExecuteAsync(It.IsAny<string>(), It.IsAny<IServiceProvider>(), It.IsAny<IExecutionProgramObjectModel?>(), It.IsAny<StartPosition?>()))
			.Returns(Task.CompletedTask);
		var model = new TestModel(this._provider.Object, services.BuildServiceProvider());
		model.Initialize(1, "/media/1.jpg");
		return model;
	}

	/// <summary>
	/// テスト用のメディアアイテムモデル
	/// </summary>
	private sealed class TestModel(IMediaItemTypeProvider provider, IServiceProvider services)
		: BaseMediaItemModel(Mock.Of<IMediaItemOperator>(), MediaType.Image, provider, services);
}