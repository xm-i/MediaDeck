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
using MediaDeck.Composition.Interfaces;
using MediaDeck.Composition.Interfaces.Services;
using MediaDeck.Composition.Interfaces.Tags;
using MediaDeck.Composition.Interfaces.Threading;
using MediaDeck.Composition.Objects;
using MediaDeck.Composition.Startup;
using MediaDeck.Core.Models.FolderManager;
using MediaDeck.Core.Models.Tools;
using MediaDeck.Core.Services.Database;
using MediaDeck.Core.Services.Update;
using MediaDeck.Core.Stores.Config;
using MediaDeck.Core.Stores.State;
using MediaDeck.MediaItemTypes.Base.Models;
using MediaDeck.Services;
using MediaDeck.ViewModels;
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
	private readonly IConfigStore _configStore;
	private readonly IStateStore _stateStore;
	private readonly ILogger<App> _logger;
	private DispatcherQueue? _dispatcherQueue;
	private IMediaEngineService? _mediaEngineService;
	private int _isShutdownCleanupCompleted;
	private bool _isStartupFailed;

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
		if (!Directory.Exists(FilePathConstants.BaseDirectory)) {
			Directory.CreateDirectory(FilePathConstants.BaseDirectory);
		}
		BuildConfigureServices();
		this._logger = Ioc.Default.GetRequiredService<ILogger<App>>();
		this.RegisterUnhandledExceptionHandlers();

		this._configStore = Ioc.Default.GetRequiredService<IConfigStore>();
		this._stateStore = Ioc.Default.GetRequiredService<IStateStore>();

		// 言語設定を UI 初期化よりも前に適用する。
		// IStringProvider は ConfigStore の生成時に既にインスタンス化されているが、
		// リソースの読み込みは最初の文字列取得まで遅延されるため、ここで設定した言語が反映される。
		var language = this._configStore.Config.LanguageConfig.Language.Value;
#if UNPACKAGED
		Microsoft.Windows.Globalization.ApplicationLanguages.PrimaryLanguageOverride = string.IsNullOrEmpty(language) ? "en" : language;
#else
		if (string.IsNullOrEmpty(language)) {
			// 空文字は言語タグとして受け付けられないため、OS 側の API で上書きを解除する
			Windows.Globalization.ApplicationLanguages.PrimaryLanguageOverride = string.Empty;
		} else {
			// Packaged では OS 側の上書き設定にも転送される。IStringProvider もこの値を参照する
			Microsoft.Windows.Globalization.ApplicationLanguages.PrimaryLanguageOverride = language;
		}
#endif
		this.InitializeComponent();
		AppDomain.CurrentDomain.ProcessExit += (_, _) => {
			this.PerformShutdownCleanup();
			Log.CloseAndFlush();
		};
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
			this.HandleStartupFailure(ex, stringProvider, splashScreen);
			return;
		}

		// メインウィンドウが表示されたらスプラッシュ画面を閉じる
		splashScreen.Close();

		this.ReportPreviousUpdateResult();

		this.StartStartupFolderScan();

		// 新しいバージョンの自動確認（起動時と起動中の一定間隔、設定で無効化できる）を開始する
		Ioc.Default.GetRequiredService<AppUpdateCheckScheduler>().Start();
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
	private void HandleStartupFailure(Exception exception, IStringProvider stringProvider, Views.SplashScreenWindow splashScreen) {
		this._isStartupFailed = true;
		this._logger.LogCritical(exception, "起動時の初期化に失敗したため、アプリケーションを終了します。");

		StartupErrorReporter.Show(exception, stringProvider, splashScreen);

		try {
			splashScreen.Close();
		} catch (Exception ex) {
			this._logger.LogWarning(ex, "起動失敗時のスプラッシュ画面のクローズに失敗しました。");
		}
		this.Exit();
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
				UiActionHelper.Notify(stringProvider => AppNotification.Warning(
					stringProvider.GetString("UpdateResult_NotAppliedFormat", unappliedVersion),
					autoCloseMs: 0));
			}
		} catch (Exception ex) {
			this._logger.LogWarning(ex, "前回の更新結果の確認に失敗しました。");
		}
	}

	/// <summary>
	/// 他プロセスからのリダイレクトアクティベーション（2 回目の起動）を処理し、既定のタブを持つ新しいウィンドウを開く。
	/// バックグラウンドスレッドから呼ばれるため、UIスレッドにディスパッチする。
	/// 起動処理中（ウィンドウの復元前）に受け取った場合は、起動処理で開かれるウィンドウがあるため何もしない。
	/// </summary>
	/// <param name="args">リダイレクトされたアクティベーション引数。</param>
	public void HandleRedirectedActivation(AppActivationArguments args) {
		this._dispatcherQueue?.TryEnqueue(() => {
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
	/// </summary>
	/// <param name="launchUpdater">プロセス終了を待って更新を適用する更新プログラムを起動する処理</param>
	public void ShutdownForUpdate(Action launchUpdater) {
		if (this._dispatcherQueue != null && !this._dispatcherQueue.HasThreadAccess) {
			this._dispatcherQueue.TryEnqueue(() => this.ShutdownForUpdate(launchUpdater));
			return;
		}

		// 起動に失敗しても終了処理は済んでおり稼働を続けられないため、記録したうえでそのまま終了する
		UpdateShutdownSequence.Run(
			() => this.PerformShutdownCleanup(optimizeDatabase: false),
			launchUpdater,
			this.Exit,
			ex => this._logger.LogError(ex, "更新プログラムの起動に失敗しました。"));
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
	/// プロセス終了時にメディアエンジン停止・状態保存・設定保存・DB最適化・接続プール解放を冪等に実行します。
	/// </summary>
	/// <param name="optimizeDatabase">DB の最適化を行うかどうか。更新適用のための終了では時間がかかるため <c>false</c> を指定する。</param>
	private void PerformShutdownCleanup(bool optimizeDatabase = true) {
		if (Interlocked.Exchange(ref this._isShutdownCleanupCompleted, 1) != 0) {
			return;
		}

		try {
			this._mediaEngineService?.Shutdown();
		} catch (Exception ex) {
			this._logger.LogError(ex, "メディアエンジンのシャットダウン中にエラーが発生しました。");
		}

		this.TrySaveStores("終了時");
		// 起動に失敗した場合は DB が未対応バージョンやマイグレーション途中の可能性があるため、最適化で触らない
		if (optimizeDatabase && !this._isStartupFailed) {
			this.OptimizeDatabase();
		}
		this.TryClearSqlitePools("終了時");
	}

	private void TrySaveStores(string phase) {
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
			.CreateLogger();

		var serviceCollection = new ServiceCollection();
		serviceCollection.AddLogging(loggingBuilder => {
#if DEBUG
			loggingBuilder.SetMinimumLevel(LogLevel.Trace);
#else
			loggingBuilder.SetMinimumLevel(LogLevel.Information);
#endif
			loggingBuilder.AddSerilog(dispose: true);
		});

		serviceCollection.AddGeneratedServices();
		Composition.DIRegistration.AddGeneratedServices(serviceCollection);
		MediaItemTypes.DIRegistration.AddGeneratedServices(serviceCollection);
		MediaItemTypes.UI.DIRegistration.AddGeneratedServices(serviceCollection);
		ViewModels.DIRegistration.AddGeneratedServices(serviceCollection);
		Core.DIRegistration.AddGeneratedServices(serviceCollection);
		Store.DIRegistration.AddGeneratedServices(serviceCollection);

		// DataBase
		var sb = new SqliteConnectionStringBuilder { DataSource = FilePathConstants.DatabaseFilePath };
		serviceCollection.AddDbContextFactory<MediaDeckDbContext>(x => {
			x.UseSqlite(sb.ConnectionString);
		},
			ServiceLifetime.Transient);

		Ioc.Default.ConfigureServices(serviceCollection.BuildServiceProvider());

		// UiDispatcher は生成したスレッドを UI スレッドとして扱うため、バックグラウンドの初期化処理で
		// 初めて解決されないよう、UI スレッド上のここで生成しておく
		Ioc.Default.GetRequiredService<IUiDispatcher>();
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
			var databaseMigrationService = Ioc.Default.GetRequiredService<IDatabaseMigrationService>();
			await databaseMigrationService.InitializeAsync(FilePathConstants.DatabaseFilePath);

			splashViewModel?.UpdateStatus(stringProvider.GetString("Splash_LoadingConfig"));
			Directory.CreateDirectory(this._configStore.Config.PathConfig.TemporaryFolderPath.Value);

			GlobalFFOptions.Configure(options => {
				options.BinaryFolder = Path.Combine(this._configStore.Config.PathConfig.FFMpegFolderPath.Value);
			});

			// 巨大な画像 1 枚でメモリやディスクを使い切らないよう、ImageMagick のリソース上限を設定する
			ImageMagickResourceLimiter.Apply();

			splashViewModel?.UpdateStatus(stringProvider.GetString("Splash_InitializingTags"));
			var tagsManager = Ioc.Default.GetRequiredService<ITagsManager>();
			await tagsManager.InitializeAsync();

			splashViewModel?.UpdateStatus(stringProvider.GetString("Splash_PreparingBackgroundTasks"));
			var backgroundTasksModel = Ioc.Default.GetRequiredService<BackgroundTasksModel>();
			backgroundTasksModel.Start();

			splashViewModel?.UpdateStatus(stringProvider.GetString("Splash_Ready"));
		});
	}

}