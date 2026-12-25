using System.Runtime.InteropServices;

namespace MediaDeck.Common.Utilities;

/// <summary>
/// PC の自動スリープまでの時間を操作するユーティリティ。
/// </summary>
public static partial class SystemSleepUtility {
	/// <summary>
	/// システムを使っているものとして、自動スリープまでの時間を数え直す指定（ES_SYSTEM_REQUIRED）。
	/// </summary>
	private const uint SystemRequired = 0x00000001;

	/// <summary>
	/// 自動スリープまでの時間を、今から数え直します。画面が消えるまでの時間には影響しません。Windows 以外では何もしません。
	/// </summary>
	/// <returns>数え直せた場合は true</returns>
	public static bool ResetIdleTimer() {
		return OperatingSystem.IsWindows() && SetThreadExecutionState(SystemRequired) != 0;
	}

	/// <summary>
	/// スレッドの実行状態を設定します。継続の指定（ES_CONTINUOUS）を付けない場合は、待機時間のタイマーを 1 回だけ戻します。
	/// </summary>
	/// <param name="executionState">実行状態のフラグ</param>
	/// <returns>以前の実行状態。失敗した場合は 0</returns>
	[LibraryImport("kernel32.dll")]
	private static partial uint SetThreadExecutionState(uint executionState);
}