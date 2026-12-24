namespace MediaDeck.ViewModels.Tags;

/// <summary>
/// タグ別名（エイリアス）の一覧を持つ ViewModel のインターフェース。
/// タグ管理画面の既存タグ編集と、新規タグ作成ダイアログの両方で <see cref="TagAliasViewModel"/> を共用するために使います。
/// </summary>
public interface ITagAliasOwner {
	/// <summary>
	/// タグ別名を削除するコマンドを取得します。
	/// </summary>
	public ReactiveCommand<TagAliasViewModel> RemoveTagAliasCommand {
		get;
	}

	/// <summary>
	/// タグ別名の内容が変更されたことを通知します。
	/// </summary>
	public void NotifyTagAliasChanged();
}