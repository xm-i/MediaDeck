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
	/// 更新適用後の再起動時に引き継ぐため、Velopack 等のフック引数を除外した起動引数を取得します。
	/// </summary>
	public static string[] StartupArguments {
		get;
		private set;
	} = [];

	/// <summary>
	/// Velopack が更新を適用してアプリを再起動した場合に、適用したバージョン（例: 1.2.0）を取得します。それ以外の起動では <c>null</c>。
	/// </summary>
	public static string? UpdatedToVersionText {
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
		Velopack.VelopackApp.Build()
			.OnRestarted(version => UpdatedToVersionText = version.ToString())
			.SetArgs(args)
			.Run();
#endif
		StartupArguments = RuntimeArgumentsParser.FilterRestartArguments(args);

		var runtimePathOptions = RuntimeArgumentsParser.Parse(args);
		if (runtimePathOptions.BaseDirectory != null) {
			FilePathConstants.OverrideBaseDirectory(runtimePathOptions.BaseDirectory);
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