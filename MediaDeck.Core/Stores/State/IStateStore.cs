using MediaDeck.Composition.Stores.State.Model;

namespace MediaDeck.Core.Stores.State;

public interface IStateStore {
	public IServiceProvider ScopedService {
		get;
	}

	public RootStateModel RootState {
		get;
	}

	public void Load();

	public void Save();

	/// <summary>
	/// 現在の内容を呼び出したスレッドで写し取り、前回の保存から変わっていればバックグラウンドで保存します。
	/// 失敗しても例外は送出せず、利用者への通知もしません。
	/// </summary>
	/// <returns>保存の完了を表すタスク</returns>
	public Task AutoSaveAsync();
}