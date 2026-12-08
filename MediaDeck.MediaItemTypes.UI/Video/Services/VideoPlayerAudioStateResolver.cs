using CommunityToolkit.Mvvm.DependencyInjection;
using MediaDeck.Composition.Stores.State.Model;

namespace MediaDeck.MediaItemTypes.UI.Video.Services;

/// <summary>
/// 配置コンテキスト ID に対応する <see cref="VideoPlayerAudioStateModel"/> を DI コンテナから解決するヘルパー。
/// </summary>
internal static class VideoPlayerAudioStateResolver {
	/// <summary>
	/// 指定した配置コンテキスト ID に対応する音量制御状態モデルを解決します。
	/// DI コンテナ未初期化等で解決できない場合は <c>null</c> を返します。
	/// </summary>
	/// <param name="contextId">配置コンテキスト ID。</param>
	/// <returns>音量制御状態モデル、または <c>null</c>。</returns>
	public static VideoPlayerAudioStateModel? TryResolve(string contextId) {
		try {
			var appState = Ioc.Default.GetService<AppStateModel>();
			return appState?.GetOrCreateVideoPlayerAudioState(contextId);
		} catch (InvalidOperationException) {
			return null;
		}
	}
}