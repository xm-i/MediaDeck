namespace MediaDeck.Core.Models.NotificationDispatcher;

/// <summary>
/// アルバム変更に関するグローバル通知を提供します。
/// </summary>
public static class AlbumNotifications {
	/// <summary>
	/// アルバム情報が更新されたときに発行される通知ストリーム。
	/// 送信元の <see cref="object"/>（通常は <see cref="Repositories.AlbumRepository"/> インスタンス）が渡されます。
	/// </summary>
	public static Subject<object?> AlbumUpdated {
		get;
	} = new();

	/// <summary>
	/// アルバムがリネームまたは削除され、パスが変わったときに UI スレッドで発行される通知ストリーム。
	/// </summary>
	public static Subject<AlbumPathChange> AlbumPathChanged {
		get;
	} = new();
}

/// <summary>
/// アルバムのパスの変更内容を表します。
/// </summary>
/// <param name="OldPath">変更前のアルバムパス。</param>
/// <param name="NewPath">変更後のアルバムパス。削除の場合は <c>null</c>。</param>
public readonly record struct AlbumPathChange(string OldPath, string? NewPath);