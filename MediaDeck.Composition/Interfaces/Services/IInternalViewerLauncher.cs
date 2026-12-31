using MediaDeck.Composition.Interfaces.MediaItemTypes.Models;

namespace MediaDeck.Composition.Interfaces.Services;

/// <summary>
/// ファイルを開く処理から、同じタブの内部ビューアを開くための窓口。
/// 重複検出のウィンドウなど、内部ビューアのない画面で作ったファイルからは開けません。
/// </summary>
public interface IInternalViewerLauncher {
	/// <summary>
	/// 内部ビューアを開く処理を登録します。
	/// </summary>
	/// <param name="open">指定したファイルを内部ビューアに表示する処理。</param>
	/// <returns>登録を解除する <see cref="IDisposable"/>。</returns>
	public IDisposable Register(Action<IMediaItemModel> open);

	/// <summary>
	/// 内部ビューアでファイルを開きます。
	/// </summary>
	/// <param name="file">開くファイル。</param>
	/// <returns>開いた場合は <c>true</c>。内部ビューアのない画面の場合は <c>false</c>。</returns>
	public bool TryOpen(IMediaItemModel file);
}