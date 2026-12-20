using GenJsonConfig.Attributes;

namespace MediaDeck.Composition.Stores.State.Model;

/// <summary>
/// ウィンドウの位置と大きさを保持するモデル。次にウィンドウを開いたときに前回の状態を復元するために使う。
/// 位置と大きさは、最大化・最小化していないとき（通常表示）の値を物理ピクセルで保持する。
/// </summary>
[Inject(InjectServiceLifetime.Transient)]
[GenerateJsonConfigDto]
public class WindowPlacementStateModel {
	/// <summary>
	/// ウィンドウの種類を表すキー。サブウィンドウの状態をウィンドウの種類ごとに保持するために使う（メインウィンドウでは使わない）。
	/// </summary>
	public string Key {
		get;
		set;
	} = string.Empty;

	/// <summary>
	/// 通常表示のときのウィンドウ左端の位置（物理ピクセル、仮想画面座標）
	/// </summary>
	public int X {
		get;
		set;
	}

	/// <summary>
	/// 通常表示のときのウィンドウ上端の位置（物理ピクセル、仮想画面座標）
	/// </summary>
	public int Y {
		get;
		set;
	}

	/// <summary>
	/// 通常表示のときのウィンドウの幅（物理ピクセル）。0 の場合はまだ保存されていない。
	/// </summary>
	public int Width {
		get;
		set;
	}

	/// <summary>
	/// 通常表示のときのウィンドウの高さ（物理ピクセル）。0 の場合はまだ保存されていない。
	/// </summary>
	public int Height {
		get;
		set;
	}

	/// <summary>
	/// 最大化されていたかどうか
	/// </summary>
	public bool IsMaximized {
		get;
		set;
	}

	/// <summary>
	/// 復元に使える大きさが保存されているかどうか
	/// </summary>
	public bool HasSize {
		get {
			return this.Width > 0 && this.Height > 0;
		}
	}

	/// <summary>
	/// <see cref="WindowPlacementStateModel"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	public WindowPlacementStateModel() {
	}

	/// <summary>
	/// <see cref="WindowPlacementStateModel"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="key">ウィンドウの種類を表すキー</param>
	public WindowPlacementStateModel(string key) {
		this.Key = key;
	}
}