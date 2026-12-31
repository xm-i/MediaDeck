using MediaDeck.Composition.Enum;

namespace MediaDeck.Composition.Interfaces.MediaItemTypes.ViewModels;

/// <summary>
/// 実行設定項目の ViewModel インターフェース。
/// </summary>
public interface IExecutionProgramConfigViewModel {
	/// <summary>
	/// メディアタイプ
	/// </summary>
	public MediaType MediaType {
		get;
	}

	/// <summary>
	/// ツール名（表示用）
	/// </summary>
	public BindableReactiveProperty<string> Name {
		get;
	}

	/// <summary>
	/// 実行方法が「MediaDeck 内で開く」かどうか
	/// </summary>
	public BindableReactiveProperty<bool> IsInternal {
		get;
	}

	/// <summary>
	/// 実行ファイルのパス
	/// </summary>
	public BindableReactiveProperty<string> Path {
		get;
	}

	/// <summary>
	/// 既定プログラムかどうか
	/// </summary>
	public BindableReactiveProperty<bool> IsDefault {
		get;
	}

	/// <summary>
	/// 設定画面で詳細を展開表示しているかどうか
	/// </summary>
	public BindableReactiveProperty<bool> IsExpanded {
		get;
	}

	/// <summary>
	/// このプログラム設定を削除するコマンド
	/// </summary>
	public ReactiveCommand RemoveCommand {
		get;
	}
}