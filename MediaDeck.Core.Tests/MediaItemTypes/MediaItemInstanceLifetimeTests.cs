using System.Runtime.CompilerServices;
using MediaDeck.Common.Base;
using MediaDeck.Composition.Database;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces;
using MediaDeck.Composition.Interfaces.MediaItemTypes;
using MediaDeck.Composition.Interfaces.MediaItemTypes.Models;
using MediaDeck.Composition.Interfaces.MediaItemTypes.ViewModels;
using MediaDeck.Composition.Interfaces.Primitives;
using MediaDeck.Composition.Tables;
using MediaDeck.MediaItemTypes.Pdf.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using Shouldly;

namespace MediaDeck.Core.Tests.MediaItemTypes;

/// <summary>
/// 一覧のファイル 1 件ごとに作るモデルと ViewModel が、DI スコープ（タブ）に保持され続けないことを検証する単体テスト。
/// </summary>
public sealed class MediaItemInstanceLifetimeTests : IDisposable {
	private readonly SqliteTestDbFactory _dbFactory = new();
	private readonly ServiceProvider _rootProvider;

	/// <summary>
	/// アプリと同じ登録内容で、UI に依存するサービスだけをモックにした DI コンテナを構築します。
	/// </summary>
	public MediaItemInstanceLifetimeTests() {
		var services = new ServiceCollection();
		services.AddLogging();
		MediaDeck.Composition.DIRegistration.AddGeneratedServices(services);
		MediaDeck.MediaItemTypes.DIRegistration.AddGeneratedServices(services);
		MediaDeck.Core.DIRegistration.AddGeneratedServices(services);
		MediaDeck.Store.DIRegistration.AddGeneratedServices(services);
		services.AddSingleton<IDbContextFactory<MediaDeckDbContext>>(this._dbFactory);
		services.AddSingleton<IStringProvider, StubStringProvider>();
		services.AddSingleton(Mock.Of<ILocationFactory>());
		services.AddSingleton(Mock.Of<IPdfDocumentOperator>());
		this._rootProvider = services.BuildServiceProvider();
	}

	/// <summary>
	/// テスト用リソースを解放します。
	/// </summary>
	public void Dispose() {
		this._rootProvider.Dispose();
		this._dbFactory.Dispose();
	}

	/// <summary>
	/// すべてのメディア種別で、生成したモデルと ViewModel がスコープの追跡対象にならない（スコープの破棄に巻き込まれない）ことを検証します。
	/// </summary>
	/// <param name="mediaType">メディア種別</param>
	[Theory]
	[InlineData(MediaType.Image)]
	[InlineData(MediaType.Video)]
	[InlineData(MediaType.Pdf)]
	[InlineData(MediaType.Archive)]
	[InlineData(MediaType.FolderGroup)]
	[InlineData(MediaType.Unknown)]
	public void CreatedInstances_AreNotTrackedByScope(MediaType mediaType) {
		var scope = this._rootProvider.CreateScope();
		var (model, viewModel) = Create(scope, mediaType);

		model.MediaType.ShouldBe(mediaType);
		viewModel.FileModel.ShouldBeSameAs(model);

		scope.Dispose();

		((DisposableBase)model).DisposeState.ShouldBe(DisposeState.NotDisposed);
		((DisposableBase)viewModel).DisposeState.ShouldBe(DisposeState.NotDisposed);

		((IDisposable)viewModel).Dispose();
		model.Dispose();
	}

	/// <summary>
	/// 検索結果の入れ替えなどで破棄したモデルと ViewModel が、スコープの生存中でも GC で回収されることを検証します。
	/// </summary>
	[Fact]
	public void DisposedInstances_AreCollectedWhileScopeIsAlive() {
		using var scope = this._rootProvider.CreateScope();
		var references = CreateAndDispose(scope);

		// ほかのスレッドのスタックなどに参照が一時的に残っていることがあるため、回収されるまで待つ
		SpinWait.SpinUntil(() => {
			GC.Collect();
			GC.WaitForPendingFinalizers();
			return references.All(x => !x.IsAlive);
		}, TestTimeouts.Wait);

		references.ShouldAllBe(x => !x.IsAlive);
		GC.KeepAlive(scope);
	}

	/// <summary>
	/// 指定した種別のモデルと ViewModel を、アプリと同じ経路で生成します。
	/// </summary>
	/// <param name="scope">生成に使う DI スコープ</param>
	/// <param name="mediaType">メディア種別</param>
	/// <returns>生成したモデルと ViewModel</returns>
	private static (IMediaItemModel Model, IMediaItemViewModel ViewModel) Create(IServiceScope scope, MediaType mediaType) {
		var service = scope.ServiceProvider.GetRequiredService<IMediaItemTypeService>();
		var filePath = Path.Combine(Path.GetTempPath(), "sample.dat");
		var model = service.CreateMediaItemModelFromRecord(new MediaItem {
			MediaItemId = 1,
			MediaType = mediaType,
			DirectoryPath = Path.GetDirectoryName(filePath)!,
			FilePath = filePath,
			Description = string.Empty,
			IsUnderFolderGroup = false,
			MediaItemTags = []
		});
		return (model, service.CreateMediaItemViewModel(model));
	}

	/// <summary>
	/// モデルと ViewModel を生成してすぐに破棄し、弱参照だけを返します。
	/// ローカル変数が呼び出し元に残って回収を妨げないよう、別メソッドに分けています。
	/// </summary>
	/// <param name="scope">生成に使う DI スコープ</param>
	/// <returns>生成したインスタンスへの弱参照</returns>
	[MethodImpl(MethodImplOptions.NoInlining)]
	private static WeakReference[] CreateAndDispose(IServiceScope scope) {
		var (model, viewModel) = Create(scope, MediaType.Image);
		((IDisposable)viewModel).Dispose();
		model.Dispose();
		return [new(model), new(viewModel)];
	}
}