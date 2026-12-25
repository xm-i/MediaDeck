using MediaDeck.Composition.Stores.Config.Model;

namespace MediaDeck.Core.Stores.Config;

public interface IConfigStore {
	public IServiceProvider ScopedService {
		get;
	}

	public ConfigModel Config {
		get;
	}

	public void Load();

	/// <summary>
	/// 現在の設定をファイルへ保存します。失敗した場合は利用者に通知します。
	/// </summary>
	/// <returns>保存できた場合は <c>true</c></returns>
	public bool Save();

	/// <summary>
	/// 現在の内容を呼び出したスレッドで写し取り、前回の保存から変わっていればバックグラウンドで保存します。
	/// 失敗しても例外は送出せず、利用者への通知もしません。
	/// </summary>
	/// <returns>保存の完了を表すタスク</returns>
	public Task AutoSaveAsync();
}