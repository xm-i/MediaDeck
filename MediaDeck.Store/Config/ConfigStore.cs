using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using AutoDiAttributes;
using GenJsonConfig;
using MediaDeck.Common.Base;
using MediaDeck.Common.Utilities;
using MediaDeck.Composition.Interfaces;
using MediaDeck.Composition.Interfaces.Services;
using MediaDeck.Composition.Objects;
using MediaDeck.Composition.Stores;
using MediaDeck.Composition.Stores.Config.Model;
using MediaDeck.Core.Models.NotificationDispatcher;
using MediaDeck.Core.Stores.Config;
using MediaDeck.Store.SerializerContext;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using R3;

namespace MediaDeck.Store.Config;

[Inject(InjectServiceLifetime.Singleton, typeof(IConfigStore))]
public class ConfigStore : DisposableBase, IConfigStore {
	private readonly ILogger<ConfigStore> _logger;
	private readonly AppNotificationDispatcher _notificationDispatcher;
	private readonly IAppPathProvider _pathProvider;
	private readonly IStringProvider? _stringProvider;

	/// <summary>
	/// 設定ファイルへの書き込み。明示的な保存と自動保存を直列にする。
	/// </summary>
	private readonly StoreFileWriter _fileWriter;

	/// <summary>
	/// 読み込めなかった設定ファイルを、まだ退避できていないかどうか。退避できるまでは、保存で元の内容を上書きしない。
	/// </summary>
	private bool _isCorruptedFileBackupPending;

	public IServiceProvider ScopedService {
		get;
	}

	public ConfigModel Config {
		get;
		private set;
	}

	protected virtual string ConfigFilePath {
		get {
			return this._pathProvider.ConfigFilePath;
		}
	}

	/// <summary>
	/// <see cref="ConfigStore"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="service">サービスプロバイダー</param>
	/// <param name="pathProvider">アプリケーションパスプロバイダー</param>
	/// <param name="stringProvider">文字列プロバイダー（省略可能）</param>
	public ConfigStore(IServiceProvider service, IAppPathProvider pathProvider, IStringProvider? stringProvider = null) {
		this.ScopedService = service;
		this._pathProvider = pathProvider;
		this._stringProvider = stringProvider ?? service.GetService<IStringProvider>();
		this._logger = service.GetRequiredService<ILogger<ConfigStore>>();
		this._notificationDispatcher = service.GetRequiredService<AppNotificationDispatcher>();
		this._fileWriter = new StoreFileWriter(() => this.ConfigFilePath, this.CreateJson, this.EnsureCorruptedFileBackedUp, this._logger);
		this.Load();
	}

	public JsonSerializerOptions JsonSerializerOptions {
		get {
			return field ??= new JsonSerializerOptions() {
				WriteIndented = true,
				TypeInfoResolver = ConfigJsonSerializerContext.Default.WithAddedModifier(ForJsonConverterRegistry.ApplyPolymorphism)
			};
		}
	}

	/// <summary>
	///     保存済み設定を読み込みます。
	/// </summary>
	/// <exception cref="StoreFileUnreadableException">ファイルが存在するのに読み込めない場合。</exception>
	[MemberNotNull(nameof(Config))]
	public void Load() {
		if (this.Config != null) {
			this._logger.LogWarning("アプリケーション設定は既に読み込まれています。インスタンスの再生成はスキップされました。");
			return;
		}

		// 読み込めないまま既定値で続けると、あとの保存で元の設定が失われるため、ここでの例外は捕捉せずに起動を中止させる
		var json = this.ReadFile();
		var scope = this.ScopedService.CreateScope().AddTo(this.CompositeDisposable);
		try {
			if (json != null) {
				try {
					var loaded = JsonSerializer.Deserialize<ConfigModelForJson>(json, this.JsonSerializerOptions);
					if (loaded != null) {
						this.Config = ConfigModelForJson.CreateModel(loaded, scope.ServiceProvider);
						this.Config.SearchDefinitions.EnsureNormalizedGroupKeyOrder();
						this.Config.ScanConfig.RemoveDuplicateExtensions();
						if (this.Config.PathConfig.FollowBaseDirectory(this._pathProvider.BaseDirectory)) {
							this._logger.LogInformation("データの保存先が変わっていたため、サムネイルと一時ファイルのフォルダを今の保存先に合わせました。");
						}
						this._fileWriter.SetSavedJson(json);
						this._logger.LogInformation("アプリケーション設定の読み込みに成功しました");
						return;
					}
				} catch (Exception e) {
					this._logger.LogError(e, "アプリケーション設定ファイルのJSON解析に失敗しました: {FilePath}", this.ConfigFilePath);
					this.NotifyCorrupted(this.TryBackupCorruptedFile());
				}
			}
		} catch (Exception ex) {
			this._logger.LogError(ex, "アプリケーション設定読み込みのスコープ生成に失敗しました");
		}

		// デフォルト設定を作成
		this.Config = scope.ServiceProvider.GetRequiredService<ConfigModel>();
		this._logger.LogWarning("デフォルトのアプリケーション設定を使用します");
	}

	/// <summary>
	/// 設定ファイルの内容を読み込みます。
	/// </summary>
	/// <returns>ファイルの内容。ファイルが存在しない場合は <c>null</c>。</returns>
	/// <exception cref="StoreFileUnreadableException">ファイルが存在するのに読み込めない場合。</exception>
	private string? ReadFile() {
		if (!File.Exists(this.ConfigFilePath)) {
			return null;
		}
		try {
			return SafeFileUtility.ReadAllTextWithRetry(this.ConfigFilePath);
		} catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) {
			throw new StoreFileUnreadableException(this.ConfigFilePath, ex);
		}
	}

	/// <summary>
	///     現在の設定をファイルへ保存します。
	/// </summary>
	/// <returns>保存できた場合は <c>true</c></returns>
	public bool Save() {
		try {
			this._fileWriter.Save();
			this._logger.LogInformation("アプリケーション設定を保存しました: {FilePath}", this.ConfigFilePath);
			return true;
		} catch (Exception e) {
			this._logger.LogError(e, "アプリケーション設定ファイルの保存に失敗しました: {FilePath}", this.ConfigFilePath);
			var message = this.GetLocalizedString("ConfigStore_SaveError_Message");
			var title = this.GetLocalizedString("ConfigStore_SaveError_Title");
			this._notificationDispatcher.Notify.OnNext(
				AppNotification.Error(message, title));
			return false;
		}
	}

	/// <inheritdoc />
	public Task AutoSaveAsync() {
		return this._fileWriter.AutoSaveAsync();
	}

	/// <summary>
	/// 現在の設定から、保存する JSON を作ります。
	/// </summary>
	/// <returns>保存する JSON</returns>
	private string CreateJson() {
		var jsonDto = ConfigModelForJson.CreateJson(this.Config);
		return JsonSerializer.Serialize(jsonDto, this.JsonSerializerOptions);
	}

	/// <summary>
	/// 読み込めなかった設定ファイルを退避します。
	/// 既定値で起動した後の保存で元の内容が失われないようにするためのものです。
	/// </summary>
	/// <returns>退避先のパス。退避できなかった場合は <c>null</c>。</returns>
	private string? TryBackupCorruptedFile() {
		this._isCorruptedFileBackupPending = true;
		try {
			var backupPath = SafeFileUtility.BackupCorruptedFile(this.ConfigFilePath, DateTime.Now);
			if (backupPath != null) {
				this._logger.LogWarning("破損したアプリケーション設定ファイルを退避しました: {BackupPath}", backupPath);
			}
			this._isCorruptedFileBackupPending = false;
			return backupPath;
		} catch (Exception ex) {
			this._logger.LogError(ex, "破損したアプリケーション設定ファイルの退避に失敗しました: {FilePath}", this.ConfigFilePath);
			return null;
		}
	}

	/// <summary>
	/// 読み込めなかった設定ファイルが退避されていることを確かめます。まだの場合は、もう一度退避を試します。
	/// </summary>
	/// <exception cref="IOException">退避できず、保存すると元の内容が失われる場合。</exception>
	private void EnsureCorruptedFileBackedUp() {
		if (!this._isCorruptedFileBackupPending) {
			return;
		}
		this.TryBackupCorruptedFile();
		if (this._isCorruptedFileBackupPending) {
			throw new IOException($"破損したアプリケーション設定ファイルを退避できていないため、上書きしません: {this.ConfigFilePath}");
		}
	}

	/// <summary>
	/// 設定ファイルが破損していたことを利用者に通知します。退避できた場合は退避先も伝えます。
	/// </summary>
	/// <param name="backupPath">退避先のパス。退避できなかった場合は <c>null</c>。</param>
	private void NotifyCorrupted(string? backupPath) {
		var message = backupPath != null
			? this.GetLocalizedString("ConfigStore_LoadError_CorruptedWithBackup", backupPath)
			: this.GetLocalizedString("ConfigStore_LoadError_Corrupted");
		var title = this.GetLocalizedString("ConfigStore_LoadError_Title");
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