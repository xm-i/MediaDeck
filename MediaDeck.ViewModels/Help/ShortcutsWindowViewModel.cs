using MediaDeck.Common.Base;
using MediaDeck.Composition.Interfaces;

namespace MediaDeck.ViewModels.Help;

/// <summary>
/// ショートカットキー一覧ウィンドウの ViewModel。
/// ショートカットキーを追加・変更したときは、この一覧と README の表も合わせて直します。
/// </summary>
[Inject(InjectServiceLifetime.Transient)]
public class ShortcutsWindowViewModel : ViewModelBase {
	private readonly IStringProvider _stringProvider;

	/// <summary>
	/// <see cref="ShortcutsWindowViewModel"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="stringProvider">文字列プロバイダー。</param>
	public ShortcutsWindowViewModel(IStringProvider stringProvider) {
		this._stringProvider = stringProvider;
		this.Groups = [
			this.CreateGroup("Shortcuts_Group_General", null,
				("Shortcuts_ShowList", ["F1"]),
				("Shortcuts_OpenSettings", ["Ctrl ,"]),
				("Shortcuts_ToggleLeftPane", ["Ctrl B"]),
				("Shortcuts_ToggleDetailPane", ["Ctrl Shift B"])),
			this.CreateGroup("Shortcuts_Group_Tabs", null,
				("Shortcuts_NewTab", ["Ctrl T"]),
				("Shortcuts_CloseTab", ["Ctrl W"]),
				("Shortcuts_SwitchTab", ["Ctrl Tab", "Ctrl Shift Tab"]),
				("Shortcuts_SelectTab", ["Ctrl 1–8", "Ctrl 9"]),
				("Shortcuts_RenameTab", ["F2"])),
			this.CreateGroup("Shortcuts_Group_Search", null,
				("Shortcuts_FocusSearch", ["Ctrl F"]),
				("Shortcuts_SearchByValue", ["Enter", "Ctrl Enter"]),
				("Shortcuts_History", ["Alt ←", "Alt →"]),
				("Shortcuts_Refresh", ["Ctrl R"]),
				("Shortcuts_SwitchView", ["Ctrl Shift 1–5"]),
				("Shortcuts_ThumbnailSize", ["Ctrl +", "Ctrl -"])),
			this.CreateGroup("Shortcuts_Group_Files", "Shortcuts_Group_Files_Note",
				("Shortcuts_OpenFile", ["Enter"]),
				("Shortcuts_SelectAll", ["Ctrl A"]),
				("Shortcuts_CopyFileOrPath", ["Ctrl C", "Ctrl Shift C"]),
				("Viewer_ContextOpenFolder", ["Ctrl E"]),
				("Viewer_ContextCompare", ["Ctrl D"]),
				("Shortcuts_Rate", ["1–5", "0"]),
				("Shortcuts_ToggleFavorite", ["F"]),
				("Viewer_ContextRenameFile", ["F2"]),
				("Shortcuts_MoveToFolder", ["Ctrl M"]),
				("Viewer_ContextRemoveFile", ["Delete"]),
				("Viewer_ContextMoveToRecycleBin", ["Shift Delete"]),
				("Shortcuts_ContextMenu", ["Shift F10"])),
			this.CreateGroup("Shortcuts_Group_Viewer", "Shortcuts_Group_Viewer_Note",
				("Shortcuts_MoveFile", ["←", "→"]),
				("Shortcuts_TurnPage", ["PageUp", "PageDown"]),
				("Shortcuts_PlayPause", ["Space"]),
				("Shortcuts_Skip", ["Shift ←", "Shift →"]),
				("Shortcuts_StepFrame", [",", "."]),
				("Shortcuts_Mute", ["M"]),
				("Shortcuts_Rate", ["1–5", "0"]),
				("Shortcuts_ToggleFavorite", ["F"]),
				("Shortcuts_FullScreen", ["F11"]),
				("Shortcuts_Slideshow", ["F5"]),
				("Shortcuts_LeaveViewer", ["Esc"])),
			this.CreateGroup("Viewer_ContextCompare", null,
				("Shortcuts_CompareSwitch", ["←", "→"]),
				("Shortcuts_Rate", ["1–5", "0"]),
				("Shortcuts_CompareClose", ["Esc"]))
		];
	}

	/// <summary>
	/// 使う場面ごとにまとめたショートカットキーを取得します。
	/// </summary>
	public IReadOnlyList<KeyboardShortcutGroup> Groups {
		get;
	}

	/// <summary>
	/// 1 つのまとまりを作ります。
	/// </summary>
	/// <param name="titleKey">見出しのリソースキー。</param>
	/// <param name="noteKey">使える条件の説明のリソースキー。ない場合は <c>null</c>。</param>
	/// <param name="items">操作の説明のリソースキーと、キーの組み合わせ（<see cref="ShortcutKeyText.Format"/> の書き方）。</param>
	/// <returns>作ったまとまり。</returns>
	private KeyboardShortcutGroup CreateGroup(string titleKey, string? noteKey, params (string DescriptionKey, string[] Keys)[] items) {
		return new(
			this._stringProvider.GetString(titleKey),
			noteKey is null ? string.Empty : this._stringProvider.GetString(noteKey),
			[.. items.Select(x => new KeyboardShortcutItem(
				[.. x.Keys.Select(keys => ShortcutKeyText.Format(this._stringProvider, keys))],
				// メニューと同じ文言を使う項目の、続きがあることを示す末尾の「...」は付けない
				this._stringProvider.GetString(x.DescriptionKey).TrimEnd('.')))]);
	}
}