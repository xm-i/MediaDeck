using MediaDeck.Composition.Interfaces.MediaItemTypes.Models;

namespace MediaDeck.Core.Services;

/// <summary>
/// <see cref="IInternalViewerLauncher"/> の実装。タブごとに 1 つ作り、そのタブの内部ビューアだけを開きます。
/// </summary>
[Inject(InjectServiceLifetime.Scoped, typeof(IInternalViewerLauncher))]
public sealed class InternalViewerLauncher : IInternalViewerLauncher {
	/// <summary>内部ビューアを開く処理。登録されていない場合は <c>null</c></summary>
	private Action<IMediaItemModel>? _open;

	/// <inheritdoc />
	public IDisposable Register(Action<IMediaItemModel> open) {
		ArgumentNullException.ThrowIfNull(open);
		this._open = open;
		return Disposable.Create(() => this._open = null);
	}

	/// <inheritdoc />
	public bool TryOpen(IMediaItemModel file) {
		if (this._open is not { } open) {
			return false;
		}
		open(file);
		return true;
	}
}