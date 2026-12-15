using MediaDeck.Composition.Enum;
using MediaDeck.ViewModels.Panes.ViewerPanes;
using Shouldly;

namespace MediaDeck.Core.Tests.ViewModels;

/// <summary>
/// <see cref="DetailPreviewViewPool{TKey, TView}"/> のキャッシュ再利用・切替・破棄制御を検証する単体テスト。
/// </summary>
public sealed class DetailPreviewViewPoolTests {
	private sealed class FakeView {
		public MediaType Kind {
			get;
			init;
		}
	}

	/// <summary>
	/// 同じキーを再度アクティブ化したとき、ファクトリを再実行せずキャッシュ済みインスタンスを再利用することを検証します。
	/// </summary>
	[Fact]
	public void Activate_SameKey_ReusesCachedInstance() {
		var pool = new DetailPreviewViewPool<MediaType, FakeView>();
		var factoryCount = 0;
		var addedCount = 0;
		var deactivatedCount = 0;
		var activatedCount = 0;

		var first = pool.Activate(
			MediaType.Video,
			factory: () => {
				factoryCount++;
				return new FakeView { Kind = MediaType.Video };
			},
			onAdded: _ => addedCount++,
			onDeactivate: _ => deactivatedCount++,
			onActivate: _ => activatedCount++);

		var second = pool.Activate(
			MediaType.Video,
			factory: () => {
				factoryCount++;
				return new FakeView { Kind = MediaType.Video };
			},
			onAdded: _ => addedCount++,
			onDeactivate: _ => deactivatedCount++,
			onActivate: _ => activatedCount++);

		second.ShouldBeSameAs(first);
		factoryCount.ShouldBe(1);
		addedCount.ShouldBe(1);
		deactivatedCount.ShouldBe(0);
		activatedCount.ShouldBe(2);
		pool.CachedCount.ShouldBe(1);
		pool.ActiveView.ShouldBeSameAs(first);
	}

	/// <summary>
	/// 別キーへ切り替えたときに前の View が非アクティブ化され、元のキーへ戻したときにキャッシュが再利用されることを検証します。
	/// </summary>
	[Fact]
	public void Activate_DifferentKeys_DeactivatesPreviousAndReusesOriginal() {
		var pool = new DetailPreviewViewPool<MediaType, FakeView>();
		var events = new List<string>();

		var videoView = pool.Activate(
			MediaType.Video,
			() => new FakeView { Kind = MediaType.Video },
			v => events.Add($"add:{v.Kind}"),
			v => events.Add($"deactivate:{v.Kind}"),
			v => events.Add($"activate:{v.Kind}"));

		var imageView = pool.Activate(
			MediaType.Image,
			() => new FakeView { Kind = MediaType.Image },
			v => events.Add($"add:{v.Kind}"),
			v => events.Add($"deactivate:{v.Kind}"),
			v => events.Add($"activate:{v.Kind}"));

		var restoredVideoView = pool.Activate(
			MediaType.Video,
			() => new FakeView { Kind = MediaType.Video },
			v => events.Add($"add:{v.Kind}"),
			v => events.Add($"deactivate:{v.Kind}"),
			v => events.Add($"activate:{v.Kind}"));

		restoredVideoView.ShouldBeSameAs(videoView);
		imageView.ShouldNotBeSameAs(videoView);
		pool.CachedCount.ShouldBe(2);
		pool.ActiveView.ShouldBeSameAs(videoView);
		events.ShouldBe([
			"add:Video",
			"activate:Video",
			"deactivate:Video",
			"add:Image",
			"activate:Image",
			"deactivate:Image",
			"activate:Video",
		]);
	}

	/// <summary>
	/// <see cref="DetailPreviewViewPool{TKey, TView}.DeactivateCurrent"/> および <see cref="DetailPreviewViewPool{TKey, TView}.Clear"/> が
	/// アクティブ View と全キャッシュ要素を正しく解放することを検証します。
	/// </summary>
	[Fact]
	public void DeactivateAndClear_CleansUpActiveAndCachedViews() {
		var pool = new DetailPreviewViewPool<MediaType, FakeView>();
		var deactivated = new List<FakeView>();
		var removed = new List<FakeView>();

		var video = pool.Activate(MediaType.Video, () => new FakeView { Kind = MediaType.Video }, _ => { }, v => deactivated.Add(v), _ => { });
		var image = pool.Activate(MediaType.Image, () => new FakeView { Kind = MediaType.Image }, _ => { }, v => deactivated.Add(v), _ => { });

		pool.DeactivateCurrent(v => deactivated.Add(v));
		pool.DeactivateCurrent(v => deactivated.Add(v));
		pool.HasActiveView.ShouldBeFalse();
		deactivated.ShouldBe([video, image]);

		pool.Clear(v => deactivated.Add(v), v => removed.Add(v));
		pool.CachedCount.ShouldBe(0);
		removed.Count.ShouldBe(2);
		removed.ShouldContain(video);
		removed.ShouldContain(image);
	}
}