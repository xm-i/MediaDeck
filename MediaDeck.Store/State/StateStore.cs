using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;

using AutoDiAttributes;
using MediaDeck.Common.Base;
using MediaDeck.Common.Utilities;
using MediaDeck.Composition.Interfaces;
using MediaDeck.Composition.Interfaces.Services;
using MediaDeck.Composition.Objects;
using MediaDeck.Composition.Stores;
using MediaDeck.Composition.Stores.State.Model;
using MediaDeck.Core.Models.NotificationDispatcher;
using MediaDeck.Core.Stores.State;
using MediaDeck.Store.SerializerContext;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using R3;

namespace MediaDeck.Store.State;

[Inject(InjectServiceLifetime.Singleton, typeof(IStateStore))]
public class StateStore : DisposableBase, IStateStore {
	private readonly ILogger<StateStore> _logger;
	private readonly AppNotificationDispatcher _notificationDispatcher;
	private readonly IAppPathProvider _pathProvider;
	private readonly IStringProvider? _stringProvider;

	/// <summary>
	/// 状態ファイルへの書き込み。明示的な保存と自動保存を直列にする。
	/// </summary>
	private readonly StoreFileWriter _fileWriter;

	/// <summary>
	/// 読み込めなかった状態ファイルを、まだ退避できていないかどうか。退避できるまでは、保存で元の内容を上書きしない。
	/// </summary>
	private bool _isCorruptedFileBackupPending;

	public IServiceProvider ScopedService {
		get;
	}

	public RootStateModel RootState {
		get;
		private set;
	}

	protected virtual string StateFilePath {
		get {
			return this._pathProvider.StateFilePath;
		}
	}

	/// <summary>
	/// <see cref="StateStore"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="service">サービスプロバイダー</param>
	/// <param name="pathProvider">アプリケーションパスプロバイダー</param>
	/// <param name="stringProvider">文字列プロバイダー（省略可能）</param>
	public StateStore(IServiceProvider service, IAppPathProvider pathProvider, IStringProvider? stringProvider = null) {
		this.ScopedService = service;
		this._pathProvider = pathProvider;
		this._stringProvider = stringProvider ?? service.GetService<IStringProvider>();
		this._logger = service.GetRequiredService<ILogger<StateStore>>();
		this._notificationDispatcher = service.GetRequiredService<AppNotificationDispatcher>();
		this._fileWriter = new StoreFileWriter(() => this.StateFilePath, this.CreateJson, this.EnsureCorruptedFileBackedUp, this._logger);
		this.Load();
	}

	public JsonSerializerOptions JsonSerializerOptions {
		get {
			return field ??= new JsonSerializerOptions() {
				WriteIndented = true,
				TypeInfoResolver = StateJsonSerializerContext.Default.WithAddedModifier(global::GenJsonConfig.ForJsonConverterRegistry.ApplyPolymorphism)
			};
		}
	}

	/// <summary>
	///     保存済み設定を読み込みます。
	/// </summary>
	/// <exception cref="StoreFileUnreadableException">ファイルが存在するのに読み込めない場合。</exception>
	[MemberNotNull(nameof(RootState))]
	public void Load() {
		// 読み込めないまま既定値で続けると、あとの保存で元の状態が失われるため、ここでの例外は捕捉せずに起動を中止させる
		var json = this.ReadFile();
		var scope = this.ScopedService.CreateScope().AddTo(this.CompositeDisposable);
		try {
			if (json != null) {
				try {
					this._logger.LogDebug("状態設定JSONを読み込みました。Length: {Length}", json.Length);
					var loaded = JsonSerializer.Deserialize<RootStateModelForJson>(json, this.JsonSerializerOptions);
					if (loaded != null) {
						this.RootState = RootStateModelForJson.CreateModel(loaded, scope.ServiceProvider);
						this._fileWriter.SetSavedJson(json);
						this._logger.LogInformation("状態設定の読み込みに成功しました");
						return;
					}
				} catch (JsonException je) {
					this._logger.LogError(je, "状態設定ファイルのJSON解析に失敗しました: {FilePath}", this.StateFilePath);
					this.NotifyCorrupted(this.TryBackupCorruptedFile());
				} catch (Exception ex) {
					this._logger.LogError(ex, "状態設定の読み込み処理中に予期しないエラーが発生しました: {FilePath}", this.StateFilePath);
					// 内容に起因する失敗の可能性があるため、既定値で上書きされる前に退避しておく
					this.TryBackupCorruptedFile();
					var message = this.GetLocalizedString("StateStore_LoadError_Unexpected");
					var title = this.GetLocalizedString("StateStore_LoadError_Title");
					this._notificationDispatcher.Notify.OnNext(
						AppNotification.Error(message, title, 0));
				}
			}
		} catch (Exception ex) {
			this._logger.LogError(ex, "状態設定読み込みのスコープ生成に失敗しました");
		}

		// デフォルト状態を作成
		try {
			var appState = scope.ServiceProvider.GetRequiredService<AppStateModel>();
			this.RootState = new RootStateModel(appState);
			this._logger.LogWarning("デフォルトの状態設定を使用します");
		} catch (Exception ex) {
			this._logger.LogError(ex, "デフォルト状態設定の作成に失敗しました");
			throw;
		}
	}

	/// <summary>
	/// 状態ファイルの内容を読み込みます。
	/// </summary>
	/// <returns>ファイルの内容。ファイルが存在しない場合は <c>null</c>。</returns>
	/// <exception cref="StoreFileUnreadableException">ファイルが存在するのに読み込めない場合。</exception>
	private string? ReadFile() {
		if (!File.Exists(this.StateFilePath)) {
			return null;
		}
		try {
			return SafeFileUtility.ReadAllTextWithRetry(this.StateFilePath);
		} catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) {
			throw new StoreFileUnreadableException(this.StateFilePath, ex);
		}
	}

	/// <summary>
	///     現在の設定をファイルへ保存します。
	/// </summary>
	public void Save() {
		try {
			this._fileWriter.Save();
			this._logger.LogInformation("状態設定を保存しました: {FilePath}", this.StateFilePath);
		} catch (IOException ie) {
			this._logger.LogError(ie, "状態設定ファイルの保存に失敗しました: {FilePath}", this.StateFilePath);
			var message = this.GetLocalizedString("StateStore_SaveError_CannotSave");
			var title = this.GetLocalizedString("StateStore_SaveError_Title");
			this._notificationDispatcher.Notify.OnNext(
				AppNotification.Error(message, title));
		} catch (JsonException je) {
			this._logger.LogError(je, "状態設定のシリアライズに失敗しました");
			var message = this.GetLocalizedString("StateStore_SaveError_Serialize");
			var title = this.GetLocalizedString("StateStore_SaveError_Title");
			this._notificationDispatcher.Notify.OnNext(
				AppNotification.Error(message, title));
		} catch (Exception ex) {
			this._logger.LogError(ex, "状態設定の保存中に予期しないエラーが発生しました");
			var message = this.GetLocalizedString("StateStore_SaveError_Unexpected");
			var title = this.GetLocalizedString("StateStore_SaveError_Title");
			this._notificationDispatcher.Notify.OnNext(
				AppNotification.Error(message, title));
		}
	}

	/// <inheritdoc />
	public Task AutoSaveAsync() {
		return this._fileWriter.AutoSaveAsync();
	}

	/// <summary>
	/// 現在の状態から、保存する JSON を作ります。
	/// </summary>
	/// <returns>保存する JSON</returns>
	private string CreateJson() {
		var jsonDto = RootStateModelForJson.CreateJson(this.RootState);
		return JsonSerializer.Serialize(jsonDto, this.JsonSerializerOptions);
	}

	/// <summary>
	/// 読み込めなかった状態ファイルを退避します。
	/// 既定値で起動した後の保存で元の内容が失われないようにするためのものです。
	/// </summary>
	/// <returns>退避先のパス。退避できなかった場合は <c>null</c>。</returns>
	private string? TryBackupCorruptedFile() {
		this._isCorruptedFileBackupPending = true;
		try {
			var backupPath = SafeFileUtility.BackupCorruptedFile(this.StateFilePath, DateTime.Now);
			if (backupPath != null) {
				this._logger.LogWarning("破損した状態ファイルを退避しました: {BackupPath}", backupPath);
			}
			this._isCorruptedFileBackupPending = false;
			return backupPath;
		} catch (Exception ex) {
			this._logger.LogError(ex, "破損した状態ファイルの退避に失敗しました: {FilePath}", this.StateFilePath);
			return null;
		}
	}

	/// <summary>
	/// 読み込めなかった状態ファイルが退避されていることを確かめます。まだの場合は、もう一度退避を試します。
	/// </summary>
	/// <exception cref="IOException">退避できず、保存すると元の内容が失われる場合。</exception>
	private void EnsureCorruptedFileBackedUp() {
		if (!this._isCorruptedFileBackupPending) {
			return;
		}
		this.TryBackupCorruptedFile();
		if (this._isCorruptedFileBackupPending) {
			throw new IOException($"破損した状態ファイルを退避できていないため、上書きしません: {this.StateFilePath}");
		}
	}

	/// <summary>
	/// 状態ファイルが破損していたことを利用者に通知します。退避できた場合は退避先も伝えます。
	/// </summary>
	/// <param name="backupPath">退避先のパス。退避できなかった場合は <c>null</c>。</param>
	private void NotifyCorrupted(string? backupPath) {
		var message = backupPath != null
			? this.GetLocalizedString("StateStore_LoadError_CorruptedWithBackup", backupPath)
			: this.GetLocalizedString("StateStore_LoadError_Corrupted");
		var title = this.GetLocalizedString("StateStore_LoadError_Title");
		this._notificationDispatcher.Notify.OnNext(
			AppNotification.Error(message, title, 0));
	}

	/// <summary>
	/// 利用者に知らせる文言をリソースから取得します。
	/// </summary>
	/// <remarks>
	/// 文字列プロバイダーがない場合（テストなど）は、特定の言語の文言を入れず、リソースキーをそのまま返す。
	/// </remarks>
	/// <param name="key">リソースキー。</param>
	/// <param name="args">書式の引数。</param>
	/// <returns>文言。</returns>
	private string GetLocalizedString(string key, params object?[] args) {
		return this._stringProvider?.GetString(key, args) ?? key;
	}
}