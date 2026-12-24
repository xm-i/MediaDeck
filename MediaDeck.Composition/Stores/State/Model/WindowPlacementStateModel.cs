using GenJsonConfig.Attributes;
using MediaDeck.Common.Utilities;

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
	/// 大きさを保存したときのディスプレイの拡大率（100% は 1.0）。拡大率を保存していなかったころの状態では 0 になる。
	/// </summary>
	public double Scale {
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
	/// 大きさの換算に使える拡大率が保存されているかどうか
	/// </summary>
	public bool HasScale {
		get {
			return WindowSizeCalculator.IsValidScale(this.Scale);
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

	/// <summary>
	/// サブウィンドウに、保存されている大きさを復元してよいかどうかを判定します。
	/// 拡大率を保存していなかったころの大きさは、高 DPI 環境では小さすぎる初期サイズのことがあるため、今の初期サイズより小さい場合は使いません。
	/// </summary>
	/// <param name="initialWidth">今の初期サイズの幅（物理ピクセル）</param>
	/// <param name="initialHeight">今の初期サイズの高さ（物理ピクセル）</param>
	/// <returns>復元してよい場合は <see langword="true"/></returns>
	public bool CanRestoreSubWindowSize(int initialWidth, int initialHeight) {
		if (!this.HasSize) {
			return false;
		}
		return this.HasScale || (this.Width >= initialWidth && this.Height >= initialHeight);
	}
}