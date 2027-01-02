using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces.MediaItemTypes.Models;
using MediaDeck.Composition.Interfaces.Services;
using MediaDeck.Composition.Objects;
using MediaDeck.Composition.Stores.State.Model;
using MediaDeck.Composition.Tables.Metadata;
using MediaDeck.ViewModels.Panes.DetailPanes;
using MediaDeck.ViewModels.Panes.ViewerPanes;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Shouldly;

namespace MediaDeck.Core.Tests.ViewModels.Panes.ViewerPanes;

/// <summary>
/// <see cref="PreviewPageInfoViewModel"/> の単体テスト。
/// </summary>
public sealed class PreviewPageInfoViewModelTests {
	private readonly Mock<IClipboardService> _clipboard = new();

	/// <summary>
	/// サイドバーを閉じている間は読み取らず、開いたときに表示中のページだけを読み取ることを検証します。
	/// </summary>
	[Fact]
	public void SetPage_ReadsOnlyWhileVisible() {
		using var uiThread = new ManualSynchronizationContext();
		using var vm = this.CreateViewModel();
		var first = new StubPage("1.jpg");
		var second = new StubPage("2.jpg");

		vm.IsAvailable.Value = true;
		vm.SetPage(first);
		vm.SetPage(second);
		uiThread.RunAll();
		first.ReadCount.ShouldBe(0);
		second.ReadCount.ShouldBe(0);

		vm.IsOpen.Value = true;
		uiThread.RunAll();

		vm.IsVisible.Value.ShouldBeTrue();
		first.ReadCount.ShouldBe(0);
		second.ReadCount.ShouldBe(1);
		GetFileName(vm).ShouldBe("2.jpg");
	}

	/// <summary>
	/// ファイル名・解像度・ファイルサイズとメタデータを並べ、検索ボタンは出さないことを検証します。
	/// </summary>
	[Fact]
	public void Content_ContainsPropertiesAndMetadata() {
		using var culture = new TestCultureScope("ja-JP");
		using var uiThread = new ManualSynchronizationContext();
		using var vm = this.CreateOpenedViewModel();
		var metadata = new MediaMetadata {
			Entries = [new MediaMetadataEntry { Key = "Exif IFD0/Make", Value = "Maker" }]
		};

		vm.SetPage(new StubPage(new PreviewPageInfo("1.jpg", 2048, new ComparableSize(40, 30), metadata)));
		uiThread.RunAll();

		var content = vm.Content.Value.ShouldNotBeNull();
		content.Properties.Select(x => (x.Key, x.Value)).ShouldBe([
			("DisplayItem_FileName", "1.jpg"),
			("Details_Property_Resolution", "40×30"),
			("Details_Property_FileSize", "2.00 KB")
		]);
		content.Metadata.Select(x => (x.Key, x.Value)).ShouldBe([("Exif IFD0/Make", "Maker")]);
		content.Properties.Concat(content.Metadata).ShouldAllBe(x => !x.CanSearch);
		content.HasNoMetadata.ShouldBeFalse();
		vm.IsContentVisible.Value.ShouldBeTrue();
	}

	/// <summary>
	/// 解像度が分からないページでは、その項目を出さず、メタデータがないことを伝えることを検証します。
	/// </summary>
	[Fact]
	public void Content_WithoutResolutionAndMetadata_OmitsThem() {
		using var uiThread = new ManualSynchronizationContext();
		using var vm = this.CreateOpenedViewModel();

		vm.SetPage(new StubPage(new PreviewPageInfo("1.jpg", 1, null, new MediaMetadata())));
		uiThread.RunAll();

		var content = vm.Content.Value.ShouldNotBeNull();
		content.Properties.Select(x => x.Key).ShouldBe(["DisplayItem_FileName", "Details_Property_FileSize"]);
		content.HasNoMetadata.ShouldBeTrue();
	}

	/// <summary>
	/// 読み取っている途中でページをめくると、前のページの読み取りを取り消し、あとから終わっても表示しないことを検証します。
	/// </summary>
	[Fact]
	public void SetPage_WhileReading_ShowsOnlyLatestPage() {
		using var uiThread = new ManualSynchronizationContext();
		using var vm = this.CreateOpenedViewModel();
		var slow = new StubPage("1.jpg", isPending: true);
		var failing = new StubPage("2.jpg", isPending: true);

		vm.SetPage(slow);
		vm.SetPage(failing);
		vm.SetPage(new StubPage("3.jpg"));
		slow.Token.IsCancellationRequested.ShouldBeTrue();
		failing.Token.IsCancellationRequested.ShouldBeTrue();
		slow.Complete();
		failing.Fail(new InvalidDataException());
		uiThread.RunAll();

		GetFileName(vm).ShouldBe("3.jpg");
		vm.HasError.Value.ShouldBeFalse();
	}

	/// <summary>
	/// 読み取れなかったページではエラーを出し、次のページを読み取れたら消すことを検証します。
	/// </summary>
	[Fact]
	public void ReadFailure_ShowsErrorUntilNextPage() {
		using var uiThread = new ManualSynchronizationContext();
		using var vm = this.CreateOpenedViewModel();
		var broken = new StubPage("1.jpg", isPending: true);
		broken.Fail(new InvalidDataException());

		vm.SetPage(new StubPage("0.jpg"));
		vm.SetPage(broken);
		uiThread.RunAll();

		vm.HasError.Value.ShouldBeTrue();
		vm.Content.Value.ShouldBeNull();
		vm.IsContentVisible.Value.ShouldBeFalse();

		vm.SetPage(new StubPage("2.jpg"));
		uiThread.RunAll();

		vm.HasError.Value.ShouldBeFalse();
		GetFileName(vm).ShouldBe("2.jpg");
	}

	/// <summary>
	/// サイドバーを閉じたときと、表示中のページがなくなったときに、読み取りを取り消して内容を消すことを検証します。
	/// </summary>
	/// <param name="closes">サイドバーを閉じるかどうか。<c>false</c> の場合は、表示中のページをなくします。</param>
	[Theory]
	[InlineData(true)]
	[InlineData(false)]
	public void HidingOrClearingPage_CancelsReadingAndClearsContent(bool closes) {
		using var uiThread = new ManualSynchronizationContext();
		using var vm = this.CreateOpenedViewModel();
		vm.SetPage(new StubPage("1.jpg"));
		uiThread.RunAll();
		vm.Content.Value.ShouldNotBeNull();
		var reading = new StubPage("2.jpg", isPending: true);
		vm.SetPage(reading);

		if (closes) {
			vm.IsOpen.Value = false;
		} else {
			vm.SetPage(null);
		}
		uiThread.RunAll();

		reading.Token.IsCancellationRequested.ShouldBeTrue();
		vm.Content.Value.ShouldBeNull();
		vm.HasError.Value.ShouldBeFalse();
	}

	/// <summary>
	/// 読み取りに時間がかかる間は、前のページの内容を隠して読み取り中と示し、終わったら戻すことを検証します。
	/// </summary>
	[Fact]
	public void SlowReading_HidesPreviousContentAndShowsLoading() {
		using var uiThread = new ManualSynchronizationContext();
		using var vm = this.CreateOpenedViewModel();
		vm.SetPage(new StubPage("1.jpg"));
		uiThread.RunAll();
		vm.IsLoading.Value.ShouldBeFalse();
		var slow = new StubPage("2.jpg", isPending: true);

		vm.SetPage(slow);
		uiThread.RunAll();
		// 読み取りを始めてすぐは、ちらつかないよう前のページの内容を残す
		GetFileName(vm).ShouldBe("1.jpg");
		WaitUntil(uiThread, () => vm.IsLoading.Value);
		vm.IsContentVisible.Value.ShouldBeFalse();

		slow.Complete();
		WaitUntil(uiThread, () => vm.IsContentVisible.Value);
		vm.IsLoading.Value.ShouldBeFalse();
		GetFileName(vm).ShouldBe("2.jpg");
	}

	/// <summary>
	/// 値のコピーと全文のダイアログで、省略していない値を使うことを検証します。
	/// </summary>
	[Fact]
	public void MetadataActions_UseFullValue() {
		using var uiThread = new ManualSynchronizationContext();
		using var vm = this.CreateViewModel();
		var value = new string('a', MetadataDetailItem.MaxPreviewLength + 1);
		var item = new MetadataDetailItem("Exif IFD0/Make", value, canSearch: false);

		vm.CopyMetadata(item);
		using var dialog = vm.CreateMetadataValueDialogViewModel(item);

		this._clipboard.Verify(x => x.SetText(value), Times.Once);
		dialog.Key.ShouldBe("Exif IFD0/Make");
		dialog.DisplayText.Value.ShouldBe(value);
	}

	/// <summary>
	/// タブを閉じて破棄したあとに、画面からページの通知が届いても、例外にならないことを検証します。
	/// </summary>
	[Fact]
	public void SetPage_AfterDispose_IsIgnored() {
		using var uiThread = new ManualSynchronizationContext();
		var vm = this.CreateOpenedViewModel();
		var page = new StubPage("1.jpg", isPending: true);
		vm.SetPage(page);

		vm.Dispose();

		page.Token.IsCancellationRequested.ShouldBeTrue();
		page.Complete();
		Should.NotThrow(() => {
			vm.SetPage(null);
			uiThread.RunAll();
		});
	}

	/// <summary>
	/// アーカイブを表示している間だけページの情報を出せることと、ほかの種類へ移ってから戻ると、開いたままになっていることを検証します。
	/// </summary>
	[Fact]
	public void IsAvailable_FollowsSelectedFileType() {
		using var env = new ViewerTestEnvironment(ViewerType.Detail);
		env.SeedItems(TestMediaItems.Create(1, mediaType: MediaType.Archive), TestMediaItems.Create(2));
		env.ReloadLibrary(2);
		var preview = env.ViewerSelector.DetailViewerViewModel.Preview;
		var pageInfo = preview.PageInfo;
		var files = preview.Library.Files.ToDictionary(x => x.FileModel.Id);

		preview.Library.SelectSingleFile(files[1]);
		pageInfo.IsAvailable.Value.ShouldBeTrue();
		pageInfo.IsVisible.Value.ShouldBeFalse();
		pageInfo.IsOpen.Value = true;
		pageInfo.IsVisible.Value.ShouldBeTrue();

		preview.Library.SelectSingleFile(files[2]);
		pageInfo.IsAvailable.Value.ShouldBeFalse();
		pageInfo.IsVisible.Value.ShouldBeFalse();

		preview.Library.SelectSingleFile(files[1]);
		pageInfo.IsVisible.Value.ShouldBeTrue();
	}

	/// <summary>
	/// 表示しているファイル名を取得します。
	/// </summary>
	/// <param name="vm">対象の ViewModel。</param>
	/// <returns>ファイル名。</returns>
	private static string GetFileName(PreviewPageInfoViewModel vm) {
		return vm.Content.Value.ShouldNotBeNull().Properties[0].Value;
	}

	/// <summary>
	/// UI スレッドの処理を進めながら、条件を満たすまで待ちます。
	/// </summary>
	/// <param name="uiThread">UI スレッドの代わりの同期コンテキスト。</param>
	/// <param name="condition">条件。</param>
	private static void WaitUntil(ManualSynchronizationContext uiThread, Func<bool> condition) {
		SpinWait.SpinUntil(() => {
			uiThread.RunAll();
			return condition();
		}, TestTimeouts.Wait).ShouldBeTrue();
	}

	/// <summary>
	/// アーカイブを表示していて、サイドバーを開いた状態の ViewModel を作ります。
	/// </summary>
	/// <returns>ViewModel。</returns>
	private PreviewPageInfoViewModel CreateOpenedViewModel() {
		var vm = this.CreateViewModel();
		vm.IsAvailable.Value = true;
		vm.IsOpen.Value = true;
		return vm;
	}

	/// <summary>
	/// ViewModel を作ります。
	/// </summary>
	/// <returns>ViewModel。</returns>
	private PreviewPageInfoViewModel CreateViewModel() {
		return new PreviewPageInfoViewModel(new StubStringProvider(), this._clipboard.Object, NullLogger<PreviewPageInfoViewModel>.Instance);
	}

	/// <summary>
	/// 読み取りの終わり方を指定できるページ。
	/// </summary>
	private sealed class StubPage : IPreviewPage {
		private readonly TaskCompletionSource<PreviewPageInfo> _source = new();
		private readonly PreviewPageInfo _info;

		/// <summary>
		/// 指定した情報をすぐに返すページを作ります。
		/// </summary>
		/// <param name="info">ページの情報。</param>
		public StubPage(PreviewPageInfo info) {
			this._info = info;
			this.Complete();
		}

		/// <summary>
		/// ファイル名だけを指定してページを作ります。
		/// </summary>
		/// <param name="fileName">ファイル名。</param>
		/// <param name="isPending"><see cref="Complete"/> か <see cref="Fail"/> を呼ぶまで、読み取りを終えないかどうか。</param>
		public StubPage(string fileName, bool isPending = false) {
			this._info = new PreviewPageInfo(fileName, 1, null, new MediaMetadata());
			if (!isPending) {
				this.Complete();
			}
		}

		/// <summary>
		/// 読み取った回数。
		/// </summary>
		public int ReadCount {
			get;
			private set;
		}

		/// <summary>
		/// 最後の読み取りに渡されたキャンセルトークン。
		/// </summary>
		public CancellationToken Token {
			get;
			private set;
		}

		/// <summary>
		/// 読み取りを終えます。
		/// </summary>
		public void Complete() {
			this._source.TrySetResult(this._info);
		}

		/// <summary>
		/// 読み取りを失敗させます。
		/// </summary>
		/// <param name="exception">例外。</param>
		public void Fail(Exception exception) {
			this._source.TrySetException(exception);
		}

		/// <inheritdoc />
		public Task<PreviewPageInfo> ReadInfoAsync(CancellationToken cancellationToken = default) {
			this.ReadCount++;
			this.Token = cancellationToken;
			return this._source.Task;
		}
	}
}