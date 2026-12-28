using MediaDeck.Common.Base;

namespace MediaDeck.ViewModels.FolderManager;

/// <summary>
/// 登録フォルダーのスキャンから除外するフォルダー 1 件の ViewModel。
/// </summary>
public class ExcludedFolderViewModel : ViewModelBase {
	/// <summary>
	/// 除外するフォルダーのパスを取得します。
	/// </summary>
	public string FolderPath {
		get;
	}

	/// <summary>
	/// 登録フォルダーから見た相対パスを取得します。
	/// </summary>
	public string DisplayPath {
		get;
	}

	/// <summary>
	/// 除外をやめるコマンドを取得します。
	/// </summary>
	public ReactiveCommand RemoveCommand {
		get;
	}

	/// <summary>
	/// <see cref="ExcludedFolderViewModel"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="rootPath">登録フォルダーのパス</param>
	/// <param name="folderPath">除外するフォルダーのパス</param>
	/// <param name="remove">除外をやめる処理</param>
	public ExcludedFolderViewModel(string rootPath, string folderPath, Action<string> remove) {
		this.FolderPath = folderPath;
		this.DisplayPath = Path.GetRelativePath(rootPath, folderPath);
		this.RemoveCommand = new ReactiveCommand().AddTo(this.CompositeDisposable);
		this.RemoveCommand.Subscribe(_ => remove(this.FolderPath)).AddTo(this.CompositeDisposable);
	}
}