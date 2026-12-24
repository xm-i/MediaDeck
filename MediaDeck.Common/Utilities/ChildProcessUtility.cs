using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace MediaDeck.Common.Utilities;

/// <summary>
/// このプロセスが起動した子プロセスを扱うユーティリティです。
/// </summary>
public static partial class ChildProcessUtility {
	/// <summary>
	/// <c>NtQueryInformationProcess</c> で基本情報を取得するときの情報クラス
	/// </summary>
	private const int ProcessBasicInformationClass = 0;

	/// <summary>
	/// このプロセスが起動した子プロセスのうち、指定した名前のものを強制終了します。
	/// 利用者や別のアプリが起動した同名のプロセスには影響しません。Windows 以外では何もしません。
	/// </summary>
	/// <param name="processNames">対象のプロセス名（拡張子なし）。</param>
	/// <returns>終了させたプロセスの「名前 (PID)」の一覧。</returns>
	public static IReadOnlyList<string> KillChildren(params IEnumerable<string> processNames) {
		ArgumentNullException.ThrowIfNull(processNames);
		if (!OperatingSystem.IsWindows()) {
			return [];
		}

		using var current = Process.GetCurrentProcess();
		var killed = new List<string>();
		foreach (var name in processNames) {
			foreach (var process in Process.GetProcessesByName(name)) {
				using (process) {
					if (TryKillChild(process, current)) {
						killed.Add($"{name} ({process.Id})");
					}
				}
			}
		}
		return killed;
	}

	/// <summary>
	/// 対象が指定した親プロセスの子であれば強制終了します。
	/// </summary>
	/// <param name="process">対象のプロセス。</param>
	/// <param name="parent">親プロセス。</param>
	/// <returns>終了させた場合は <c>true</c>。</returns>
	private static bool TryKillChild(Process process, Process parent) {
		try {
			// 親の PID は再利用されるため、親より後に起動したことも確認する
			if (GetParentProcessId(process) != parent.Id || process.StartTime < parent.StartTime) {
				return false;
			}
			process.Kill();
			return true;
		} catch (Exception ex) when (ex is InvalidOperationException or Win32Exception or NotSupportedException) {
			// 確認中に終了した、または権限がなく確認できないプロセスは対象外とする
			return false;
		}
	}

	/// <summary>
	/// 親プロセスの ID を取得します。
	/// </summary>
	/// <param name="process">対象のプロセス。</param>
	/// <returns>親プロセスの ID。取得できない場合は <c>null</c>。</returns>
	private static int? GetParentProcessId(Process process) {
		var status = NtQueryInformationProcess(process.Handle, ProcessBasicInformationClass, out var info, Marshal.SizeOf<ProcessBasicInformation>(), out _);
		return status == 0 ? (int)info.InheritedFromUniqueProcessId : null;
	}

	[LibraryImport("ntdll.dll")]
	private static partial int NtQueryInformationProcess(nint processHandle, int processInformationClass, out ProcessBasicInformation processInformation, int processInformationLength, out int returnLength);

	/// <summary>
	/// Win32 の <c>PROCESS_BASIC_INFORMATION</c> 構造体
	/// </summary>
	[StructLayout(LayoutKind.Sequential)]
	private struct ProcessBasicInformation {
		public nint ExitStatus;
		public nint PebBaseAddress;
		public nint AffinityMask;
		public nint BasePriority;
		public nint UniqueProcessId;
		public nint InheritedFromUniqueProcessId;
	}
}