using MediaDeck.Composition.Constants;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces.Tags;
using MediaDeck.Composition.Stores.Config.Model;
using MediaDeck.Core.Models.CustomProperties;
using MediaDeck.Core.Models.DisplayItems;
using MediaDeck.ViewModels.Panes.ViewerPanes;
using Moq;
using ObservableCollections;
using R3;
using Shouldly;

namespace MediaDeck.Core.Tests.ViewModels.Panes.ViewerPanes;

/// <summary>
/// <see cref="WrapViewerViewModel.CreateCardLayoutSource"/> の単体テスト。
/// </summary>
public sealed class MediaCardLayoutTests : IDisposable {
	private readonly DisplayItemsConfigModel _config = new();
	private readonly ObservableList<ITagModel> _tags = [];
	private readonly Subject<ITagModel> _tagChanged = new();
	private readonly Subject<Unit> _usageCountChanged = new();
	private readonly List<MediaCardLayout> _layouts = [];
	private readonly IDisposable _subscription;

	private readonly CustomPropertiesManager _customProperties = TestCustomProperties.CreateManager();

	/// <summary>
	/// <see cref="MediaCardLayoutTests"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	public MediaCardLayoutTests() {
		var tagsManager = new Mock<ITagsManager>();
		tagsManager.SetupGet(x => x.Tags).Returns(this._tags);
		tagsManager.SetupGet(x => x.TagChanged).Returns(this._tagChanged);
		tagsManager.SetupGet(x => x.UsageCountChanged).Returns(this._usageCountChanged);
		this._subscription = WrapViewerViewModel
			.CreateCardLayoutSource(this._config, new MediaCardItemFormatter(new StubStringProvider(), this._customProperties), tagsManager.Object, this._customProperties)
			.Subscribe(this._layouts.Add);
		this._layouts.Clear();
	}

	/// <summary>
	/// 購読と通知を破棄します。
	/// </summary>
	public void Dispose() {
		this._subscription.Dispose();
		this._tagChanged.Dispose();
		this._usageCountChanged.Dispose();
	}

	/// <summary>
	/// 設定を変えるたびに、新しい並びを 1 回だけ流すことを検証します。
	/// </summary>
	[Fact]
	public void ConfigChanged_EmitsNewLayout() {
		this._config.OverlayItems.Value = [new(DisplayItemIds.Rate, OverlayCorner.TopLeft)];
		this._layouts.ShouldHaveSingleItem().OverlayItems.ShouldHaveSingleItem().Item.ShouldBe(DisplayItemIds.Rate);
		this._layouts[0].InfoRows.ShouldBe(DisplayItemCatalog.DefaultInfoRows);

		this._config.InfoRows.Value = [[new(DisplayItemIds.FileSize)]];
		this._layouts.Count.ShouldBe(2);
		this._layouts[1].InfoRows.ShouldHaveSingleItem().ShouldBe([DisplayItemIds.FileSize]);
		this._layouts[1].ShowsTags.ShouldBeFalse();
	}

	/// <summary>
	/// タグの変更は、カードにタグを表示しているときだけ伝えることを検証します。
	/// </summary>
	[Fact]
	public void TagsChanged_EmitsOnlyWhenTagsAreShown() {
		var tag = Mock.Of<ITagModel>();
		this._tags.Add(tag);
		this.NotifyTagChanges(tag);
		this._layouts.ShouldBeEmpty();

		this._config.InfoRows.Value = [[new(DisplayItemIds.Tags)]];
		this._layouts.Clear();
		this._tags.Add(tag);
		this.NotifyTagChanges(tag);

		this._layouts.Count.ShouldBe(3);
		this._layouts.Distinct().Count().ShouldBe(3);
		this._layouts.ShouldAllBe(x => x.ShowsTags);
	}

	/// <summary>
	/// タグの名前の変更・使用回数の変更・削除を、1 回ずつ通知します。
	/// </summary>
	/// <param name="tag">対象のタグ</param>
	private void NotifyTagChanges(ITagModel tag) {
		this._tagChanged.OnNext(tag);
		this._usageCountChanged.OnNext(Unit.Default);
		this._tags.Remove(tag);
	}
}