using MediaDeck.Composition.Interfaces.Tags;
using MediaDeck.Composition.Interfaces.Threading;
using MediaDeck.Core.Models.Tags;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace MediaDeck.Core.Tests;

/// <summary>
/// テスト用の <see cref="TagUsageCountUpdater"/> を作るヘルパー。
/// </summary>
internal static class TestTagUsageCountUpdater {
	/// <summary>
	/// 呼び出し元のスレッドですぐに反映する <see cref="TagUsageCountUpdater"/> を作ります。
	/// </summary>
	/// <param name="tagsManager">使用回数を更新するタグマネージャー（省略時は何もしない）</param>
	/// <returns>作成したインスタンス</returns>
	public static TagUsageCountUpdater Create(ITagsManager? tagsManager = null) {
		var dispatcher = new Mock<IUiDispatcher>();
		dispatcher.Setup(x => x.RunAsync(It.IsAny<Action>())).Returns<Action>(action => {
			action();
			return Task.CompletedTask;
		});
		return new TagUsageCountUpdater(tagsManager ?? Mock.Of<ITagsManager>(), dispatcher.Object, NullLogger<TagUsageCountUpdater>.Instance);
	}
}