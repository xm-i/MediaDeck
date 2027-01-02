using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.DependencyInjection;
using FFMpegCore;
using MapControl;
using MediaDeck.Composition.Constants;
using MediaDeck.Composition.Database;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces;
using MediaDeck.Composition.Interfaces.Services;
using MediaDeck.Composition.Interfaces.Tags;
using MediaDeck.Composition.Interfaces.Threading;
using MediaDeck.Composition.Objects;
using MediaDeck.Composition.Startup;
using MediaDeck.Composition.Stores;
using MediaDeck.Composition.Utils;
using MediaDeck.Core.Models.CustomProperties;
using MediaDeck.Core.Models.FolderManager;
using MediaDeck.Core.Models.Maps;
using MediaDeck.Core.Models.Tools;
using MediaDeck.Core.Services.AutoSave;
using MediaDeck.Core.Services.Database;
using MediaDeck.Core.Services.FileChangeMonitor;
using MediaDeck.Core.Services.Logging;
using MediaDeck.Core.Services.Shutdown;
using MediaDeck.Core.Services.ThumbnailFolder;
using MediaDeck.Core.Services.Update;
using MediaDeck.Core.Stores.Config;
using MediaDeck.Core.Stores.State;
using MediaDeck.MediaItemTypes.Base.Models;
using MediaDeck.Services;
using MediaDeck.ViewModels;
using MediaDeck.ViewModels.Tabs;
using MediaDeck.Views.FolderManager;
using MediaDeck.Views.Helpers;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.Windows.AppLifecycle;
using Serilog;

namespace MediaDeck;

/// <summary>
/// アプリケーションのエントリー動作とDI・ライフサイクルを管理するクラス。
/// </summary>
public partial class App {
	/// <summary>
	/// 終了処理中の表示を出すまでの時間
	/// </summary>
	private static readonly TimeSpan ShutdownProgressDelay = TimeSpan.FromMilliseconds(700);

	/// <summary>
	/// 終了時にバックグラウンド処理の停止を待つ時間の上限
	/// </summary>
	private static readonly TimeSpan WorkerStopTimeout = TimeSpan.FromSeconds(6);

	/// <summary>
	/// 終了時に DB 書き込みの完了を待つ時間の上限
	/// </summary>
	private static readonly TimeSpan DatabaseStopTimeout = TimeSpan.FromSeconds(2);

	/// <summary>
	/// 終了時の DB 最適化を待つ時間の上限。VACUUM は途中で終了しても SQLite が元の状態を保つため、打ち切ってよい
	/// </summary>
	private static readonly TimeSpan DatabaseOptimizeTimeout = TimeSpan.FromSeconds(30);

	/// <summary>
	/// OS の終了時にバックグラウンド処理の停止を待つ時間の上限。OS は約 5 秒しか待たないため、状態の保存まで収まる長さにする
	/// </summary>
	private static readonly TimeSpan SessionEndingStopTimeout = TimeSpan.FromSeconds(2);

	/// <summary>
	/// 各段階の上限時間を過ぎても終了しない場合に、強制終了するまでの猶予
	/// </summary>
	private static readonly TimeSpan ShutdownWatchdogMargin = TimeSpan.FromSeconds(7);

	private readonly IConfigStore _configStore;
	private readonly IStateStore _stateStore;
	private readonly ILogger<App> _logger;
	private DispatcherQueue? _dispatcherQueue;
	private IMediaEngineService? _mediaEngineService;
	private int _isShutdownCleanupCompleted;
	private bool _isStartupFailed;
	private volatile bool _isBackgroundStarted;
	private bool _isRelaunchRequested;
	private volatile bool _canRelaunch;
	private int _isRelaunchStarted;
	private Timer? _shutdownWatchdog;
	private bool _isBackgroundStopped;
	private MapControl.Caching.ImageFileCache? _mapTileCache;
	private static ServiceProvider? _rootServiceProvider;
	private readonly CompositeDisposable _disposable = [];

	/// <summary>
	/// 終了処理が始まっているかどうかを取得します。
	/// </summary>
	public bool IsShuttingDown {
		get;
		private set;
	}

	/// <summary>
	/// 終了処理が済み、ウィンドウを閉じてよい状態かどうかを取得します。
	/// </summary>
	public bool IsExiting {
		get;
		private set;
	}

	/// <summary>
	/// メインUIスレッドの <see cref="Microsoft.UI.Dispatching.DispatcherQueue"/> を取得します。
	/// </summary>
	public DispatcherQueue? DispatcherQueue {
		get {
			return this._dispatcherQueue;
		}
	}

	/// <summary>
	/// <see cref="App"/> クラスの新しいインスタンスを初期化し、DI・ロガーおよび未処理例外ハンドラを構築する。
	/// </summary>
	public App() {
		var baseDirectoryError = TryCreateBaseDirectory();
		BuildConfigureServices();
		this._logger = Ioc.Default.GetRequiredService<ILogger<App>>();
		if (baseDirectoryError != null) {
			this.ExitBeforeStartup(baseDirectoryError);
		}
		this.RegisterUnhandledExceptionHandlers();

		this._configStore = this.LoadStoreOrExit<IConfigStore>();

		// 言語設定を UI 初期化よりも前に適用する。
		// ConfigStore の初期化（SearchDefinitionsConfigModel 等）で既に文字列取得が走っている可能性があるため、
		// 言語設定の適用直後に StringProvider のリソースキャッシュをリセットする。
		var language = this._configStore.Config.LanguageConfig.Language.Value;
#if UNPACKAGED
		// Unpackaged では上書きを空にできないため、「システム既定」のときは OS の表示言語に近い対応言語を選ぶ
		var displayLanguage = string.IsNullOrEmpty(language)
			? ViewModels.Preferences.Config.LanguageConfigPageViewModel.ResolveSystemDefaultLanguage(System.Globalization.CultureInfo.CurrentUICulture)
			: language;
		Microsoft.Windows.Globalization.ApplicationLanguages.PrimaryLanguageOverride = displayLanguage;
		// Unpackaged では上書きが WinUI に内蔵された文言（スイッチの「オン」「オフ」など）に反映されないため、プロセスの UI 言語にも設定する
		if (!Common.Utilities.ProcessUILanguageUtility.TrySet(displayLanguage)) {
			this._logger.LogWarning("プロセスの UI 言語を設定できませんでした。一部の文言が OS の言語で表示されます。Language={Language}", displayLanguage);
		}
#else
		if (string.IsNullOrEmpty(language)) {
			// 空文字は言語タグとして受け付けられないため、OS 側の API で上書きを解除する
			Windows.Globalization.ApplicationLanguages.PrimaryLanguageOverride = string.Empty;
		} else {
			// Packaged では OS 側の上書き設定にも転送される。IStringProvider もこの値を参照する
			Microsoft.Windows.Globalization.ApplicationLanguages.PrimaryLanguageOverride = language;
		}
#endif
		if (Ioc.Default.GetService<IStringProvider>() is Services.Localization.StringProvider stringProvider) {
			stringProvider.ResetResources();
			// 日付・数値の書式やファイルサイズの単位が文言の言語と食い違わないよう、.NET のカルチャを表示言語に合わせる。
			// 日付の形式と週の始まりは、設定で選ばれていればそれに置き換える
			var languageConfig = this._configStore.Config.LanguageConfig;
			Common.Utilities.AppCultureResolver.Apply(
				stringProvider.LanguageTag,
				languageConfig.DateFormat.Value.ToShortDatePattern(),
				languageConfig.FirstDayOfWeek.Value);
		}
		// 読み込めなかったときのエラーを設定された言語で表示できるよう、言語設定の適用後に読み込む
		this._stateStore = this.LoadStoreOrExit<IStateStore>();
		this.InitializeComponent();
		// 最後のウィンドウが閉じただけでは終了させず、すべての終了経路で終了処理を通す
		this.DispatcherShutdownMode = DispatcherShutdownMode.OnExplicitShutdown;
		AppDomain.CurrentDomain.ProcessExit += (_, _) => {
			this.PerformShutdownCleanup();
			Log.CloseAndFlush();
		};
	}

	/// <summary>
	/// データの保存先のフォルダーを作ります。
	/// </summary>
	/// <returns>作れなかった場合（ドライブが接続されていないなど）は、その内容を表す例外。使える場合は <c>null</c>。</returns>
	private static BaseDirectoryUnavailableException? TryCreateBaseDirectory() {
		try {
			Directory.CreateDirectory(FilePathConstants.BaseDirectory);
			return null;
		} catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException) {
			return new BaseDirectoryUnavailableException(FilePathConstants.BaseDirectory, ex);
		}
	}

	/// <summary>
	/// 起動を続けられないエラーを表示して、プロセスを終了します。
	/// </summary>
	/// <param name="exception">起動を続けられない原因。</param>
	[DoesNotReturn]
	private void ExitBeforeStartup(Exception exception) {
		this._logger.LogCritical(exception, "起動を続けられないため、アプリケーションを終了します。");
		StartupErrorReporter.Show(exception, Ioc.Default.GetRequiredService<IStringProvider>(), null);
		Log.CloseAndFlush();
		// ウィンドウもディスパッチャーの処理もまだ始まっておらず Exit() では終了できないため、プロセスを直接終了する
		Environment.Exit(1);
	}

	/// <summary>
	/// 設定または状態のストアを読み込みます。ファイルがあるのに読み込めない場合は、
	/// 既定値での保存で元の内容が失われないよう、エラーを表示してプロセスを終了します。
	/// </summary>
	/// <typeparam name="T">ストアの型。</typeparam>
	/// <returns>読み込んだストア。</returns>
	private T LoadStoreOrExit<T>() where T : class {
		try {
			return Ioc.Default.GetRequiredService<T>();
		} catch (StoreFileUnreadableException ex) {
			this.ExitBeforeStartup(ex);
			throw;
		}
	}

	/// <summary>
	/// アプリケーション起動時の初期化とメインウィンドウ復元を実行する。
	/// </summary>
	/// <param name="args">起動リクエストとプロセスに関する詳細情報。</param>
	protected override async void OnLaunched(LaunchActivatedEventArgs args) {
		this._dispatcherQueue = DispatcherQueue.GetForCurrentThread();
		this._mediaEngineService = Ioc.Default.GetRequiredService<IMediaEngineService>();

		// スプラッシュ画面を表示
		var stringProvider = Ioc.Default.GetRequiredService<IStringProvider>();
		var splashScreen = new Views.SplashScreenWindow(this._configStore, stringProvider);
		splashScreen.Activate();

		// async void のため、ここで例外を捕捉しないとプロセスがクラッシュしてユーザーには原因が分からない
		try {
			// サムネイルを読み書きする処理が動き出す前に、使う場所を決める
			await Ioc.Default.GetRequiredService<ThumbnailFolderRelocationService>().ResolveAsync(splashScreen.ConfirmThumbnailFolderAsync);

			await this.InitializeAsync(splashScreen.ViewModel);

			var windowManager = Ioc.Default.GetRequiredService<WindowManager>();
			windowManager.RestoreWindows();

			// 登録フォルダ数が0件の場合はフォルダ管理画面を自動で開く
			if (this._configStore.Config.FolderManagerConfig.Folders.Count == 0) {
				var windowService = Ioc.Default.GetRequiredService<IWindowService>();
				var mainWindow = windowManager.Windows.Count > 0 ? windowManager.Windows[0].Window : null;
				windowService.ActivateCentered<FolderManagerWindow>(mainWindow);
			}
		} catch (Exception ex) {
			await this.HandleStartupFailureAsync(ex, stringProvider, splashScreen);
			return;
		}

		// メインウィンドウが表示されたらスプラッシュ画面を閉じる
		splashScreen.Close();

		// 異常終了や強制終了で失われる変更を減らすため、ウィンドウの復元が済んでから自動保存を始める
		Ioc.Default.GetRequiredService<StoreAutoSaveService>().Start();

		this.ReportPreviousUpdateResult();
		this.ReportRestoreResult();
		this.ReportThumbnailFolderRelocation();

		this.StartStartupFolderScan();

		// 新しいバージョンの自動確認（起動時と起動中の一定間隔、設定で無効化できる）を開始する
		Ioc.Default.GetRequiredService<AppUpdateCheckScheduler>().Start();

		// LAN 内 Web ビューア。DB の初期化が済んでから、「MediaDeck の起動時に開始する」設定の場合はサーバーを開始する
		Ioc.Default.GetRequiredService<IWebViewerService>().Initialize();
	}

	/// <summary>
	/// 起動時自動スキャン設定が有効な場合、登録フォルダーのスキャンをバックグラウンドで開始します。
	/// </summary>
	private void StartStartupFolderScan() {
		var folderManager = Ioc.Default.GetRequiredService<FolderManagerModel>();
		_ = RunAsync();

		async Task RunAsync() {
			try {
				if (await folderManager.ScanStartupFoldersAsync()) {
					this._logger.LogInformation("起動時の自動スキャンを実行しました。");
				}
			} catch (Exception ex) {
				this._logger.LogError(ex, "起動時のフォルダースキャンに失敗しました。");
			} finally {
				folderManager.Dispose();
			}
		}
	}

	/// <summary>
	/// 起動処理の失敗をログに記録してユーザーに通知し、アプリケーションを終了する。
	/// </summary>
	/// <param name="exception">起動処理で発生した例外。</param>
	/// <param name="stringProvider">文字列リソースプロバイダー。</param>
	/// <param name="splashScreen">表示中のスプラッシュ画面。</param>
	/// <returns>アプリケーションの終了を要求するまでの処理を表すタスク。</returns>
	private async Task HandleStartupFailureAsync(Exception exception, IStringProvider stringProvider, Views.SplashScreenWindow splashScreen) {
		this._isStartupFailed = true;
		this._logger.LogCritical(exception, "起動時の初期化に失敗したため、アプリケーションを終了します。");

		StartupErrorReporter.Show(exception, stringProvider, splashScreen, await this.CreateDatabaseRecoveryMessageAsync(exception));

		try {
			splashScreen.Close();
		} catch (Exception ex) {
			this._logger.LogWarning(ex, "起動失敗時のスプラッシュ画面のクローズに失敗しました。");
		}
		this.Exit();
	}

	/// <summary>
	/// 起動の失敗がデータベースの破損によるものであれば、バックアップから戻す方法の案内を作る。
	/// </summary>
	/// <param name="exception">起動処理で発生した例外。</param>
	/// <returns>案内の文言。データベースの破損による失敗でない場合や、案内を作れない場合は <c>null</c>。</returns>
	private async Task<string?> CreateDatabaseRecoveryMessageAsync(Exception exception) {
		try {
			return await Ioc.Default.GetRequiredService<DatabaseRecoveryGuide>().CreateMessageAsync(exception);
		} catch (Exception ex) {
			// 案内を作れなくても、起動に失敗したこと自体は必ず知らせる
			this._logger.LogWarning(ex, "データベースを戻す方法の案内を作れませんでした。");
			return null;
		}
	}

	/// <summary>
	/// アプリケーション全体の未処理例外ハンドラを登録する。
	/// </summary>
	private void RegisterUnhandledExceptionHandlers() {
		AppDomain.CurrentDomain.UnhandledException += (_, e) => {
			if (e.ExceptionObject is Exception exception) {
				this._logger.LogError(exception, "UnhandledException (IsTerminating={IsTerminating})", e.IsTerminating);
			} else {
				this._logger.LogError("UnhandledException (IsTerminating={IsTerminating}): {ExceptionObject}", e.IsTerminating, e.ExceptionObject);
			}
			if (e.IsTerminating) {
				Log.CloseAndFlush();
			}
		};
		TaskScheduler.UnobservedTaskException += (_, e) => {
			this._logger.LogError(e.Exception, "TaskScheduler UnobservedTaskException");
		};
		this.UnhandledException += (_, e) => {
			this._logger.LogError(e.Exception, "XAML UnhandledException: {Message}", e.Message);
		};
		ObservableSystem.RegisterUnhandledExceptionHandler(e => {
			if (e is OperationCanceledException) {
				this._logger.LogDebug(e, "R3 UnhandledException (canceled)");
				return;
			}
			if (this.IsExiting && e is ObjectDisposedException) {
				// 終了時のサービスの破棄で、実行中だった画面の検索などが中断されただけのため、キャンセルと同じ扱いにする
				this._logger.LogDebug(e, "R3 UnhandledException (disposed on exit)");
				return;
			}
			this._logger.LogError(e, "R3 UnhandledException");
			// コマンドの購読内などで漏れた例外はログにしか残らず、利用者には操作が無反応に見えるため通知する
			UiActionHelper.NotifyUnexpectedError();
		});
	}

	/// <summary>
	/// 前回の更新の結果（適用して再起動した、または適用できずに残っている）を利用者に通知します。
	/// 更新プログラムはアプリの終了後に動くため、その成否はここでしか伝えられない。
	/// </summary>
	private void ReportPreviousUpdateResult() {
		try {
			var status = Ioc.Default.GetRequiredService<IUpdatePackageInstaller>().GetLaunchStatus();
			if (status.AppliedVersionText is { } appliedVersion) {
				UiActionHelper.Notify(stringProvider => AppNotification.Success(
					stringProvider.GetString("UpdateResult_AppliedFormat", appliedVersion)));
			} else if (status.UnappliedVersionText is { } unappliedVersion) {
				this._logger.LogWarning("前回の更新が適用されていません。Version: {Version}", unappliedVersion);
				if (string.Equals(unappliedVersion, this._configStore.Config.EnvironmentConfig.SkippedUpdateVersion.Value, StringComparison.Ordinal)) {
					// スキップしたバージョンは、起動のたびに知らせない
					return;
				}
				UiActionHelper.Notify(stringProvider => AppNotification.Warning(
					stringProvider.GetString("UpdateResult_NotAppliedFormat", unappliedVersion),
					autoCloseMs: 0));
			}
		} catch (Exception ex) {
			this._logger.LogWarning(ex, "前回の更新結果の確認に失敗しました。");
		}
	}

	/// <summary>
	/// 今回の起動でデータベースをバックアップから復元した場合に、その結果を利用者に通知します。
	/// </summary>
	private void ReportRestoreResult() {
		if (Ioc.Default.GetRequiredService<DatabaseRestoreService>().Outcome is not { } outcome) {
			return;
		}
		UiActionHelper.Notify(stringProvider => outcome.IsSucceeded
			? AppNotification.Success(
				stringProvider.GetString("Maintenance_RestoreSucceededFormat", outcome.BackupCreatedAt?.ToString("g", System.Globalization.CultureInfo.CurrentCulture)),
				autoCloseMs: 0)
			: AppNotification.Error(stringProvider.GetString("Maintenance_RestoreFailed")));
	}

	/// <summary>
	/// 今回の起動で、データの保存先の変更に合わせてサムネイルの場所を変えた場合に、そのことを利用者に通知します。
	/// </summary>
	private void ReportThumbnailFolderRelocation() {
		if (Ioc.Default.GetRequiredService<ThumbnailFolderRelocationService>().AutomaticRelocation is not { } relocation) {
			return;
		}
		UiActionHelper.Notify(stringProvider => relocation.HasCurrentThumbnails
			? AppNotification.Info(
				stringProvider.GetString("ThumbnailFolder_FollowedFormat", relocation.CurrentFolder),
				autoCloseMs: 0)
			: AppNotification.Warning(
				stringProvider.GetString("ThumbnailFolder_ThumbnailsNotFound"),
				autoCloseMs: 0));
	}

	/// <summary>
	/// 他プロセスからのリダイレクトアクティベーション（2 回目の起動）を処理し、既定のタブを持つ新しいウィンドウを開く。
	/// バックグラウンドスレッドから呼ばれるため、UIスレッドにディスパッチする。
	/// 起動処理中（ウィンドウの復元前）に受け取った場合は、起動処理で開かれるウィンドウがあるため何もしない。
	/// </summary>
	/// <param name="args">リダイレクトされたアクティベーション引数。</param>
	public void HandleRedirectedActivation(AppActivationArguments args) {
		if (this._canRelaunch) {
			// 終了の直前に行き違いで届いた要求。UI スレッドは既に止まっていることがあるため、このスレッドで起動し直す
			this.Relaunch();
			return;
		}
		this._dispatcherQueue?.TryEnqueue(() => {
			if (this.IsShuttingDown) {
				// 終了処理と新しいプロセスが同時に DB を使わないよう、終了処理が済んでから起動し直す
				this._logger.LogInformation("終了処理中に起動要求を受け取ったため、終了後に起動し直します。Kind={Kind}", args.Kind);
				this._isRelaunchRequested = true;
				if (this._canRelaunch) {
					this.Relaunch();
				}
				return;
			}
			try {
				var windowManager = Ioc.Default.GetRequiredService<WindowManager>();
				if (this._isStartupFailed || windowManager.WindowCount == 0) {
					this._logger.LogInformation("起動処理中のため、2 回目の起動要求を無視しました。Kind={Kind}", args.Kind);
					return;
				}
				windowManager.CreateAndShowWindow();
			} catch (Exception ex) {
				// ディスパッチャー上の例外はプロセスを終了させるため、ここで捕捉する
				this._logger.LogError(ex, "2 回目の起動要求によるウィンドウの作成に失敗しました。");
			}
		});
	}

	/// <summary>
	/// 更新を適用するためにアプリケーションを終了します。
	/// 更新プログラムはプロセスの終了を一定時間（Velopack は 60 秒）しか待たないため、
	/// 時間のかかる DB の最適化（VACUUM）を省いた終了処理を先に済ませてから更新プログラムを起動し、直後に終了します。
	/// 既に終了処理が始まっている場合は更新を適用せずに終了し、次回起動時に未適用として通知します。
	/// </summary>
	/// <param name="launchUpdater">プロセス終了を待って更新を適用する更新プログラムを起動する処理</param>
	public void ShutdownForUpdate(Action launchUpdater) {
		this.BeginShutdown(launchUpdater);
	}

	/// <summary>
	/// アプリケーションを終了します。バックグラウンド処理を停止し、状態を保存してから終了します。
	/// どのスレッドから何度呼び出しても、終了処理は 1 回だけ実行します。
	/// </summary>
	public void RequestShutdown() {
		this.BeginShutdown(null);
	}

	/// <summary>
	/// アプリケーションを再起動します。通常の終了処理を済ませてから起動し直します。
	/// </summary>
	public void RequestRestart() {
		this._isRelaunchRequested = true;
		this.BeginShutdown(null);
	}

	/// <summary>
	/// 終了処理を UI スレッドで開始します。
	/// </summary>
	/// <param name="launchUpdater">終了処理のあとで起動する更新プログラム。更新のための終了でない場合は <c>null</c></param>
	private void BeginShutdown(Action? launchUpdater) {
		if (this._dispatcherQueue is { HasThreadAccess: false } dispatcherQueue) {
			dispatcherQueue.TryEnqueue(() => this.BeginShutdown(launchUpdater));
			return;
		}
		if (this.IsShuttingDown) {
			return;
		}
		this.IsShuttingDown = true;
		this.StopAutoSave();
		this._logger.LogInformation("アプリケーションの終了処理を開始します。ForUpdate={ForUpdate}", launchUpdater != null);
		this._shutdownWatchdog = new Timer(_ => this.ForceExit(), null, WorkerStopTimeout + DatabaseStopTimeout + ShutdownWatchdogMargin, Timeout.InfiniteTimeSpan)
			.AddTo(this._disposable);

		// 更新プログラムの起動に失敗しても終了処理は済んでおり稼働を続けられないため、記録したうえでそのまま終了する
		_ = UpdateShutdownSequence.RunAsync(
			() => this.CleanupWithProgressAsync(optimizeDatabase: launchUpdater == null),
			launchUpdater ?? this.RelaunchIfRequested,
			() => {
				this.IsExiting = true;
				this._logger.LogInformation("アプリケーションを終了します。");
				this.DisposeServices();
				this.Exit();
			},
			ex => this._logger.LogError(ex, "終了処理中にエラーが発生しました。"));
	}

	/// <summary>
	/// サムネイル作成などに使う FFMpegCore へ、実際に使う FFmpeg フォルダを設定します。
	/// </summary>
	/// <remarks>
	/// 古いバージョンが自動で保存した絶対パスの既定値は空欄（付属の FFmpeg を使う）へ戻し、
	/// アプリのフォルダを移動したあとも付属の FFmpeg を見つけられるようにする。
	/// </remarks>
	private void ConfigureFFMpeg() {
		var ffmpegFolderPath = this._configStore.Config.PathConfig.FFMpegFolderPath;
		if (FFMpegFolderPathResolver.IsLegacyDefaultPath(ffmpegFolderPath.Value)) {
			this._logger.LogInformation("自動保存されていた FFmpeg フォルダの既定値を空欄に戻します。Path={FFmpegPath}", ffmpegFolderPath.Value);
			ffmpegFolderPath.Value = string.Empty;
			this._configStore.Save();
		}

		var resolution = FFMpegFolderPathResolver.Resolve(ffmpegFolderPath.Value);
		if (resolution.IsFallback) {
			this._logger.LogWarning("指定された FFmpeg フォルダに必要なファイルがそろっていないため、付属の FFmpeg を使います。Path={FFmpegPath}, Missing={MissingFiles}", ffmpegFolderPath.Value, string.Join(", ", FFMpegFolderPathResolver.GetMissingFiles(ffmpegFolderPath.Value)));
		}

		GlobalFFOptions.Configure(options => {
			options.BinaryFolder = resolution.FolderPath;
		});
	}

	/// <summary>
	/// 終了処理を実行し、すぐに終わらない場合は処理中であることを表示します。
	/// </summary>
	/// <param name="optimizeDatabase">DB の最適化を行うかどうか</param>
	/// <returns>終了処理を表すタスク</returns>
	private async Task CleanupWithProgressAsync(bool optimizeDatabase) {
		var windowManager = Ioc.Default.GetRequiredService<WindowManager>();
		try {
			// 設定画面などは閉じるときに内容を保存するため、状態を保存する前に閉じる
			Ioc.Default.GetRequiredService<IWindowService>().CloseAllSubWindows();
			windowManager.SetInputEnabled(false);
		} catch (Exception ex) {
			this._logger.LogError(ex, "終了時のウィンドウの後始末に失敗しました。");
		}
		this.SavePendingEdits();

		var cleanupTask = this.CleanupAsync(optimizeDatabase);
		// 例外は最後の await で受け取るため、ここでは抑止して完了したかどうかだけを見る（UI スレッドで続ける）
		await cleanupTask.WaitAsync(ShutdownProgressDelay).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing | ConfigureAwaitOptions.ContinueOnCapturedContext);
		if (!cleanupTask.IsCompleted) {
			try {
				var owner = windowManager.Windows.FirstOrDefault(x => x.Window != null)?.Window;
				new Views.ShutdownProgressWindow(this._configStore, Ioc.Default.GetRequiredService<IStringProvider>(), owner).Activate();
			} catch (Exception ex) {
				this._logger.LogWarning(ex, "終了処理中の表示に失敗しました。");
			}
		}
		await cleanupTask;
	}

	/// <summary>
	/// 入力したまま保存していない内容の保存を始めます。DB への書き込みを締め切ると保存できなくなるため、処理の停止より前に呼び出します。
	/// </summary>
	private void SavePendingEdits() {
		try {
			Ioc.Default.GetRequiredService<ITabScopeFactory>().SavePendingEdits();
		} catch (Exception ex) {
			this._logger.LogError(ex, "終了時の入力内容の保存に失敗しました。");
		}
	}

	/// <summary>
	/// バックグラウンド処理の停止、状態の保存、DB の最適化と接続の解放を順に行います。
	/// </summary>
	/// <param name="optimizeDatabase">DB の最適化を行うかどうか</param>
	/// <returns>終了処理を表すタスク</returns>
	private async Task CleanupAsync(bool optimizeDatabase) {
		var stopped = await this.StopBackgroundWorkAsync(WorkerStopTimeout, DatabaseStopTimeout);
		this._isBackgroundStopped = stopped;
		if (Interlocked.Exchange(ref this._isShutdownCleanupCompleted, 1) != 0) {
			return;
		}

		// メディアエンジンの停止が応答しなくなっても状態が残るよう、先に保存する
		this.TrySaveStores("終了時");
		this.ShutdownMediaEngine();
		// 止まらなかった処理が DB を使っている可能性がある場合は、最適化で待たされないよう省く
		if (optimizeDatabase && stopped && !this._isStartupFailed) {
			this._shutdownWatchdog?.Change(DatabaseOptimizeTimeout + ShutdownWatchdogMargin, Timeout.InfiniteTimeSpan);
			var optimizeTask = Task.Run(this.OptimizeDatabase);
			await optimizeTask.WaitAsync(DatabaseOptimizeTimeout).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing | ConfigureAwaitOptions.ContinueOnCapturedContext);
			if (!optimizeTask.IsCompleted) {
				this._logger.LogWarning("終了処理: データベースの最適化が {TimeoutMs}ms 以内に終わらなかったため、待機を打ち切ります。", (long)DatabaseOptimizeTimeout.TotalMilliseconds);
			}
		}
		this.TryClearSqlitePools("終了時");
		this._shutdownWatchdog?.Change(ShutdownWatchdogMargin, Timeout.InfiniteTimeSpan);
	}

	/// <summary>
	/// 設定と状態の自動保存を停止します。終了処理でウィンドウを閉じていく途中の状態を保存しないよう、終了処理の最初に呼び出します。
	/// </summary>
	private void StopAutoSave() {
		try {
			Ioc.Default.GetRequiredService<StoreAutoSaveService>().Stop();
		} catch (Exception ex) {
			this._logger.LogError(ex, "自動保存の停止に失敗しました。");
		}
	}

	/// <summary>
	/// バックグラウンド処理を停止します。起動処理でまだ開始していない場合は何もしません。
	/// </summary>
	/// <param name="workerTimeout">監視とワーカーの停止を待つ時間の上限</param>
	/// <param name="databaseTimeout">DB 書き込みの完了を待つ時間の上限</param>
	/// <returns>すべて時間内に停止した場合は true</returns>
	private Task<bool> StopBackgroundWorkAsync(TimeSpan workerTimeout, TimeSpan databaseTimeout) {
		return this._isBackgroundStarted
			? Ioc.Default.GetRequiredService<GracefulShutdownService>().StopAsync(workerTimeout, databaseTimeout)
			: Task.FromResult(true);
	}

	/// <summary>
	/// DI コンテナと、コンテナが管理するサービスを破棄します。
	/// 止まらなかった処理が残っている場合は、使用中のサービスを破棄しないよう何もせず、プロセスの終了に任せます。
	/// </summary>
	private void DisposeServices() {
		if (!this._isBackgroundStopped) {
			return;
		}
		try {
			this._mapTileCache?.Dispose();
			this._mapTileCache = null;
		} catch (Exception ex) {
			this._logger.LogWarning(ex, "終了時の地図タイルキャッシュの破棄中にエラーが発生しました。");
		}
		try {
			_rootServiceProvider?.Dispose();
		} catch (Exception ex) {
			this._logger.LogError(ex, "終了時のサービスの破棄中にエラーが発生しました。");
		}
	}

	/// <summary>
	/// 状態の保存が済んだあとに単一インスタンスの登録を外し、再起動を頼まれていた場合や、終了処理中に起動要求を受けていた場合は起動し直します。
	/// </summary>
	private void RelaunchIfRequested() {
		// 以後の起動は、終了途中のこのプロセスへ転送されず、新しいプロセスとしてそのまま起動する
		AppInstance.GetCurrent().UnregisterKey();
		this._canRelaunch = true;
		if (this._isRelaunchRequested) {
			this.Relaunch();
		}
	}

	/// <summary>
	/// このプロセスを終了して起動し直します。複数回呼ばれても 1 回だけ実行します。
	/// </summary>
	private void Relaunch() {
		if (Interlocked.Exchange(ref this._isRelaunchStarted, 1) != 0) {
			return;
		}
		Log.Information("アプリケーションを起動し直します。");
		var reason = AppInstance.Restart(RuntimeArgumentsParser.FormatRestartCommandLine(Program.StartupArguments) ?? string.Empty);
		// 成功した場合はここに戻らない
		this._logger.LogError("アプリケーションの再起動に失敗しました。Reason={Reason}", reason);
	}

	/// <summary>
	/// Windows のシャットダウンやサインアウトでプロセスが終了させられる直前に、処理の停止と状態の保存を同期的に済ませます。
	/// </summary>
	public void HandleSessionEnding() {
		if (this.IsExiting) {
			return;
		}
		this._logger.LogInformation("OS の終了要求を受け取ったため、状態を保存して終了します。");
		this.IsShuttingDown = true;
		this.StopAutoSave();
		this.SavePendingEdits();
		try {
			// UI スレッドを止めて待つため、UI スレッドを必要とする処理は待ちきれないことがある（その場合は打ち切る）
			var stopTask = this.StopBackgroundWorkAsync(SessionEndingStopTimeout, TimeSpan.FromSeconds(1));
			if (!stopTask.Wait(SessionEndingStopTimeout + TimeSpan.FromSeconds(1.5))) {
				this._logger.LogWarning("OS の終了に間に合わせるため、バックグラウンド処理の停止の待機を打ち切ります。");
			}
		} catch (Exception ex) {
			this._logger.LogError(ex, "OS の終了時にバックグラウンド処理の停止に失敗しました。");
		}
		Interlocked.Exchange(ref this._isShutdownCleanupCompleted, 1);
		this.TrySaveStores("OS 終了時");
		this.TryClearSqlitePools("OS 終了時");
		// アプリだけの終了要求（更新の適用など）では OS がプロセスを終了させずに待つことがあるため、自分でも終了する
		this._dispatcherQueue?.TryEnqueue(() => {
			this.IsExiting = true;
			this.Exit();
		});
	}

	/// <summary>
	/// 終了処理が応答しなくなった場合に、プロセスが残り続けないよう強制終了します。
	/// </summary>
	private void ForceExit() {
		Log.Fatal("終了処理が時間内に終わらなかったため、プロセスを強制終了します。");
		if (Interlocked.Exchange(ref this._isShutdownCleanupCompleted, 1) == 0) {
			Task.Run(() => this.TrySaveStores("強制終了時")).Wait(TimeSpan.FromSeconds(2));
		}
		Log.CloseAndFlush();
		using var process = System.Diagnostics.Process.GetCurrentProcess();
		process.Kill();
	}

	/// <summary>
	/// Microsoft Store パッケージ更新など OS 側でプロセスが終了される可能性のある操作の直前に、
	/// アプリケーションの稼働状態を壊さずに現在の状態・設定の保存と SQLite 接続プールの解放を実行します。
	/// </summary>
	public void SaveStateForPendingExit() {
		this.TrySaveStores("更新適用前");
		this.TryClearSqlitePools("更新適用前");
	}

	/// <summary>
	/// 終了処理を通らずにプロセスが終了する場合（起動の失敗など）の最後の砦として、メディアエンジンの停止と状態・設定の保存を行います。
	/// 通常の終了処理が済んでいる場合は何もしません。
	/// </summary>
	private void PerformShutdownCleanup() {
		if (Interlocked.Exchange(ref this._isShutdownCleanupCompleted, 1) != 0) {
			return;
		}

		this.TrySaveStores("終了時");
		this.ShutdownMediaEngine();
		this.TryClearSqlitePools("終了時");
	}

	/// <summary>
	/// メディアエンジンを停止し、残っているプレイヤーを解放します。
	/// </summary>
	private void ShutdownMediaEngine() {
		try {
			this._mediaEngineService?.Shutdown();
		} catch (Exception ex) {
			this._logger.LogError(ex, "メディアエンジンのシャットダウン中にエラーが発生しました。");
		}
	}

	/// <summary>
	/// 状態と設定を保存します。起動に失敗した場合は、利用者による変更がまだ無いため保存しません。
	/// 新しいバージョンのデータを開けずに終了するときに、このバージョンが知らない設定を消してしまうのを防ぎます。
	/// </summary>
	/// <param name="phase">ログに残す、保存のきっかけ。</param>
	private void TrySaveStores(string phase) {
		if (this._isStartupFailed) {
			return;
		}

		try {
			this._stateStore.Save();
		} catch (Exception ex) {
			this._logger.LogError(ex, "{Phase}の状態保存中にエラーが発生しました。", phase);
		}

		try {
			this._configStore.Save();
		} catch (Exception ex) {
			this._logger.LogError(ex, "{Phase}の設定保存中にエラーが発生しました。", phase);
		}
	}

	private void TryClearSqlitePools(string phase) {
		try {
			SqliteConnection.ClearAllPools();
		} catch (Exception ex) {
			this._logger.LogError(ex, "{Phase}のSQLite接続プールクリア中にエラーが発生しました。", phase);
		}
	}

	/// <summary>
	/// データベースの最適化を実行する。毎回の VACUUM は DB が大きいと終了を遅くするため、空きページが多いときだけ行う。
	/// </summary>
	private void OptimizeDatabase() {
		try {
			var dbFactory = Ioc.Default.GetRequiredService<IDbContextFactory<MediaDeckDbContext>>();
			using var db = dbFactory.CreateDbContext();
			DatabaseMaintenance.OptimizeOnShutdown(db, this._logger);
		} catch (Exception ex) {
			Log.Error(ex, "データベースの最適化中にエラーが発生しました。");
		}
	}

	/// <summary>
	/// Serilog ロガーおよび DI コンテナのサービス構成を構築します。
	/// </summary>
	private static void BuildConfigureServices() {
		// Serilog設定
		string[] logFields = [
			"{Timestamp:yyyy-MM-dd HH:mm:ss.fff}",
			"{Level:u4}",
			"{ThreadId:00}",
			"{Message:j}",
			"{SourceContext}",
			"{NewLine}{Exception}"
		];

		// アプリ内ログコンソールで起動中のログを確認できるよう、ファイルとは別にメモリ上にも直近のログを保持する。
		// ロガーは DI コンテナより先に作るため、バッファもここで生成してコンテナへはインスタンスとして登録する
		var logBuffer = new AppLogBuffer();

		Log.Logger = new LoggerConfiguration()
			.Enrich.WithThreadId()
#if DEBUG
			.MinimumLevel.Verbose()
			.MinimumLevel.Override("Microsoft.EntityFrameworkCore", Serilog.Events.LogEventLevel.Information)
			.MinimumLevel.Override("Microsoft.EntityFrameworkCore.Database.Command", Serilog.Events.LogEventLevel.Debug)
#else
			.MinimumLevel.Information()
			.MinimumLevel.Override("Microsoft.EntityFrameworkCore", Serilog.Events.LogEventLevel.Warning)
#endif
			.WriteTo.Debug(outputTemplate: string.Join("｜", logFields))
			.WriteTo.File(Path.Combine(FilePathConstants.BaseDirectory, "log", ".log"),
				rollingInterval: RollingInterval.Month,
				outputTemplate: string.Join("\t", logFields))
			// デバッグビルドの大量の詳細ログで直近のエラーが押し出されないよう、メモリ上には情報以上だけを残す
			.WriteTo.Sink(new AppLogBufferSink(logBuffer), restrictedToMinimumLevel: Serilog.Events.LogEventLevel.Information)
			.CreateLogger();

		var serviceCollection = new ServiceCollection();
		serviceCollection.AddLogging(loggingBuilder => {
#if DEBUG
			loggingBuilder.SetMinimumLevel(LogLevel.Trace);
#else
			loggingBuilder.SetMinimumLevel(LogLevel.Information);
#endif
			// コンテナの破棄後のエラーも記録できるよう、ロガーはプロセスの終了時に閉じる
			loggingBuilder.AddSerilog(dispose: false);
		});

		serviceCollection.AddSingleton<IAppLogBuffer>(logBuffer);
		serviceCollection.AddGeneratedServices();
		Composition.DIRegistration.AddGeneratedServices(serviceCollection);
		MediaItemTypes.DIRegistration.AddGeneratedServices(serviceCollection);
		MediaItemTypes.UI.DIRegistration.AddGeneratedServices(serviceCollection);
		ViewModels.DIRegistration.AddGeneratedServices(serviceCollection);
		Core.DIRegistration.AddGeneratedServices(serviceCollection);
		Store.DIRegistration.AddGeneratedServices(serviceCollection);
		WebViewer.DIRegistration.AddGeneratedServices(serviceCollection);

		// DataBase
		var sb = new SqliteConnectionStringBuilder { DataSource = FilePathConstants.DatabaseFilePath };
		serviceCollection.AddDbContextFactory<MediaDeckDbContext>(x => {
			x.UseSqlite(sb.ConnectionString);
		},
			ServiceLifetime.Transient);

		_rootServiceProvider = serviceCollection.BuildServiceProvider();
		Ioc.Default.ConfigureServices(_rootServiceProvider);

		// UiDispatcher は生成したスレッドを UI スレッドとして扱うため、バックグラウンドの初期化処理で
		// 初めて解決されないよう、UI スレッド上のここで生成しておく
		Ioc.Default.GetRequiredService<IUiDispatcher>();
	}

	/// <summary>
	/// 一時フォルダを作ります。作れなくても、動画のサムネイルの作成などが使えないだけのため、起動は続けます。
	/// </summary>
	private void CreateTemporaryFolder() {
		var path = this._configStore.Config.PathConfig.TemporaryFolderPath.Value;
		try {
			Directory.CreateDirectory(path);
		} catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException) {
			this._logger.LogError(ex, "一時フォルダを作成できませんでした: {Path}", path);
		}
	}

	/// <summary>
	/// 地図タイルのディスクキャッシュを設定します。
	/// キャッシュフォルダを作成できない場合は、既定のメモリキャッシュのまま続行します。
	/// </summary>
	private void ConfigureMapTileCache() {
		TileImageLoader.DefaultCacheExpiration = TimeSpan.FromDays(7);

		var tileCachePath = Path.Combine(this._configStore.Config.PathConfig.TemporaryFolderPath.Value, "MapTileCache");
		try {
			Directory.CreateDirectory(tileCachePath);
			var cache = new MapControl.Caching.ImageFileCache(
				new MapControl.Caching.ImageFileCacheOptions {
					Path = tileCachePath,
					ExpirationScanFrequency = TimeSpan.FromHours(1),
				},
				Ioc.Default.GetService<ILoggerFactory>());
			TileImageLoader.Cache = new KeyLockedTileCache(cache);
			this._mapTileCache = cache;
		} catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException) {
			this._logger.LogWarning(ex, "地図タイルのディスクキャッシュを作成できないため、メモリキャッシュを使用します: {Path}", tileCachePath);
		}
	}

	private async Task InitializeAsync(SplashScreenViewModel? splashViewModel = null) {

		await Task.Run(async () => {
			var stringProvider = Ioc.Default.GetRequiredService<IStringProvider>();
			splashViewModel?.UpdateStatus(stringProvider.GetString("Splash_CleaningUpStates"));

			// OpenStreetMapのタイルサーバーにアクセスする際のUser-Agentを設定
			var version = Assembly.GetEntryAssembly()?.GetName().Version;
			var versionString = version != null ? $"{version.Major}.{version.Minor}.{version.Build}" : "1.0.0";
			ImageLoader.HttpClient.DefaultRequestHeaders.Add("User-Agent", AppLinkConstants.CreateUserAgent(versionString));

			// 画像メタデータ取得にSJISが必要
			Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);


			splashViewModel?.UpdateStatus(stringProvider.GetString("Splash_InitializingDatabase"));
			// バックアップからの復元が予約されていれば、データベースを開く前に入れ替える
			await Ioc.Default.GetRequiredService<DatabaseRestoreService>().InitializeDatabaseAsync();

			splashViewModel?.UpdateStatus(stringProvider.GetString("Splash_LoadingConfig"));
			this.CreateTemporaryFolder();
			this.ConfigureMapTileCache();

			this.ConfigureFFMpeg();

			// 巨大な画像 1 枚でメモリやディスクを使い切らないよう、ImageMagick のリソース上限を設定する
			ImageMagickResourceLimiter.Apply();
			// 中身が SVG や MVG などのファイルを、拡張子が画像でも描画命令として処理しないよう、画像に使わない危険な形式を無効にする
			ImageMagickFormatRestriction.Apply();
			// サムネイルを作る処理が動き出す前に、この PC で表示できる形式に決める
			ThumbnailImageUtility.UseJpeg = !await WebPDisplaySupport.IsAvailableAsync(this._logger);

			splashViewModel?.UpdateStatus(stringProvider.GetString("Splash_InitializingTags"));
			var tagsManager = Ioc.Default.GetRequiredService<ITagsManager>();
			await tagsManager.InitializeAsync();
			// 一覧に出す項目や並べ替えの設定で使うため、画面を表示する前に読んでおく
			await Ioc.Default.GetRequiredService<CustomPropertiesManager>().InitializeAsync();

			splashViewModel?.UpdateStatus(stringProvider.GetString("Splash_PreparingBackgroundTasks"));
			var backgroundTasksModel = Ioc.Default.GetRequiredService<BackgroundTasksModel>();
			backgroundTasksModel.Start();
			Ioc.Default.GetRequiredService<FileChangeMonitorService>().StartMonitoring();
			this._isBackgroundStarted = true;

			splashViewModel?.UpdateStatus(stringProvider.GetString("Splash_Ready"));
		});

		// MapBase の静的コンストラクタが WinUI のブラシ等を生成するため、UI スレッド上で設定する
		MapBase.ImageFadeDuration = TimeSpan.FromMilliseconds(80);
	}

}