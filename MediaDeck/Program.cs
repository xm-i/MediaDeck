using System.Runtime.InteropServices;
using System.Threading;
using MediaDeck.Composition.Constants;
using MediaDeck.Composition.Startup;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;

namespace MediaDeck;

/// <summary>
/// アプリケーションのエントリーポイントを提供します。
/// </summary>
public static partial class Program {
	/// <summary>
	/// 更新適用後などの再起動時に引き継ぐため、Velopack 等のフック引数を除外し、データの保存先を絶対パスにした起動引数を取得します。
	/// </summary>
	public static string[] StartupArguments {
		get;
		private set;
	} = [];

	/// <summary>
	/// Velopack の更新プログラムがアプリを再起動した場合に、起動したバージョン（例: 1.2.0）を取得します。それ以外の起動では <c>null</c>。
	/// 更新の適用に失敗して元のバージョンを再起動した場合も値が入るため、更新できたかどうかは <see cref="Composition.Objects.UpdateLaunchStatus.Resolve"/> で判定します。
	/// </summary>
	public static string? RestartedVersionText {
		get;
		private set;
	}

	/// <summary>
	/// WinUI 3 プロセスの実行要件を確認します。
	/// </summary>
	[LibraryImport("Microsoft.ui.xaml.dll")]
	private static partial void XamlCheckProcessRequirements();

	/// <summary>
	/// アプリケーションのメインエントリーポイントです。
	/// </summary>
	/// <param name="args">コマンドライン引数。</param>
	[STAThread]
	public static void Main(string[] args) {
#if UNPACKAGED
		// 適用待ちの更新は起動時に自動で適用しない。更新プログラムは配置先で動いているアプリをすべて強制終了するため、
		// 2 回目の起動（新しいウィンドウを開く操作）で実行中のアプリが状態を保存できずに終わってしまう。
		// 残っている更新は IUpdatePackageInstaller.GetLaunchStatus で利用者に知らせ、更新の画面からやり直してもらう
		Velopack.VelopackApp.Build()
			.SetAutoApplyOnStartup(false)
			.OnRestarted(version => RestartedVersionText = version.ToString())
			.SetArgs(args)
			.Run();
#endif
		StartupArguments = RuntimeArgumentsParser.FilterRestartArguments(args);

		if (RuntimeArgumentsParser.Parse(args).BaseDirectory is { } baseDirectory) {
#if UNPACKAGED
			baseDirectory = VelopackInstallLocation.KeepOutOfAppDirectory(AppContext.BaseDirectory, baseDirectory, FilePathConstants.DefaultBaseDirectory);
#endif
			FilePathConstants.OverrideBaseDirectory(baseDirectory);
			StartupArguments = RuntimeArgumentsParser.ReplaceBaseDirectory(StartupArguments, baseDirectory);
		}

		XamlCheckProcessRequirements();

		// 単一インスタンスチェック
		if (!AppLifeCycleManager.TrySetAsMainInstance()) {
			return;
		}

		Application.Start(static (p) => {
			var context = new DispatcherQueueSynchronizationContext(DispatcherQueue.GetForCurrentThread());
			SynchronizationContext.SetSynchronizationContext(context);
			_ = new App();
		});
	}
}