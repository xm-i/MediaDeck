using System.Globalization;
using MediaDeck.Common.Base;
using MediaDeck.Common.Utilities;
using MediaDeck.Composition.Interfaces;
using MediaDeck.Composition.Interfaces.Services;
using MediaDeck.Composition.Objects;
using MediaDeck.Core.Services.Database;
using Microsoft.Extensions.Logging;

namespace MediaDeck.ViewModels.Tools;

/// <summary>
/// メンテナンス画面の、データベースのバックアップの作成・一覧・復元・削除の ViewModel。
/// </summary>
[Inject(InjectServiceLifetime.Transient)]
public class DatabaseBackupsViewModel : ViewModelBase {
	private readonly DatabaseBackupService _backupService;
	private readonly DatabaseRestoreService _restoreService;
	private readonly IAppNotificationService _notificationService;
	private readonly IStringProvider _stringProvider;
	private readonly ILogger<DatabaseBackupsViewModel> _logger;

	/// <summary>
	/// <see cref="DatabaseBackupsViewModel"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="backupService">バックアップの作成・一覧取得・削除を行うサービス。</param>
	/// <param name="restoreService">バックアップから復元するサービス。</param>
	/// <param name="notificationService">画面を閉じたあとに結果を伝えるための通知サービス。</param>
	/// <param name="stringProvider">文字列リソース。</param>
	/// <param name="logger">ロガー。</param>
	public DatabaseBackupsViewModel(
		DatabaseBackupService backupService,
		DatabaseRestoreService restoreService,
		IAppNotificationService notificationService,
		IStringProvider stringProvider,
		ILogger<DatabaseBackupsViewModel> logger) {
		this._backupService = backupService;
		this._restoreService = restoreService;
		this._notificationService = notificationService;
		this._stringProvider = stringProvider;
		this._logger = logger;
		this.IsLoading = new BindableReactiveProperty<bool>(false).AddTo(this.CompositeDisposable);
		this.IsBusy = new BindableReactiveProperty<bool>(false).AddTo(this.CompositeDisposable);
		this.IsEmpty = new BindableReactiveProperty<bool>(false).AddTo(this.CompositeDisposable);
		this.ErrorMessage = new BindableReactiveProperty<string>(string.Empty).AddTo(this.CompositeDisposable);
		this.SuccessMessage = new BindableReactiveProperty<string>(string.Empty).AddTo(this.CompositeDisposable);
		this.SummaryText = new BindableReactiveProperty<string>(string.Empty).AddTo(this.CompositeDisposable);
		this.Items = new BindableReactiveProperty<IReadOnlyList<DatabaseBackupItem>>([]).AddTo(this.CompositeDisposable);
		this.RefreshCommand = new ReactiveCommand().AddTo(this.CompositeDisposable);
		this.RefreshCommand.SubscribeAwait(async (_, _) => await this.LoadAsync(), AwaitOperation.Drop).AddTo(this.CompositeDisposable);
		this.CreateCommand = this.IsBusy.Select(x => !x).ToReactiveCommand().AddTo(this.CompositeDisposable);
		this.CreateCommand.SubscribeAwait(async (_, _) => await this.CreateAsync(), AwaitOperation.Drop).AddTo(this.CompositeDisposable);
	}

	/// <summary>
	/// 一覧を読み込み中かどうかを取得します。
	/// </summary>
	public BindableReactiveProperty<bool> IsLoading {
		get;
	}

	/// <summary>
	/// バックアップの作成中、または復元するバックアップの確認中かどうかを取得します。
	/// </summary>
	public BindableReactiveProperty<bool> IsBusy {
		get;
	}

	/// <summary>
	/// 読み込んだ結果、バックアップが 1 件も無かったかどうかを取得します。
	/// </summary>
	public BindableReactiveProperty<bool> IsEmpty {
		get;
	}

	/// <summary>
	/// 直近の操作のエラーメッセージを取得します。エラーが無い場合は空です。
	/// </summary>
	public BindableReactiveProperty<string> ErrorMessage {
		get;
	}

	/// <summary>
	/// 直近の操作が成功したことを伝えるメッセージを取得します。伝えることが無い場合は空です。
	/// </summary>
	public BindableReactiveProperty<string> SuccessMessage {
		get;
	}

	/// <summary>
	/// 件数と合計サイズの表示を取得します。バックアップが無い場合は空です。
	/// </summary>
	public BindableReactiveProperty<string> SummaryText {
		get;
	}

	/// <summary>
	/// バックアップの行を、新しいものから順に取得します。
	/// </summary>
	public BindableReactiveProperty<IReadOnlyList<DatabaseBackupItem>> Items {
		get;
	}

	/// <summary>
	/// 一覧を読み込み直すコマンドを取得します。
	/// </summary>
	public ReactiveCommand RefreshCommand {
		get;
	}

	/// <summary>
	/// 今のデータベースのバックアップを作成するコマンドを取得します。
	/// </summary>
	public ReactiveCommand CreateCommand {
		get;
	}

	/// <summary>
	/// バックアップの一覧を読み込んで表示を更新します。
	/// </summary>
	/// <returns>非同期タスク。</returns>
	public async Task LoadAsync() {
		this.ClearMessages();
		await this.ReloadAsync();
	}

	/// <summary>
	/// 今のデータベースのバックアップを作成し、一覧を読み込み直します。
	/// 作成中に画面が閉じられた場合も作成は続け、結果は通知で伝えます。
	/// </summary>
	/// <returns>非同期タスク。</returns>
	public async Task CreateAsync() {
		this.ClearMessages();
		this.IsBusy.Value = true;
		var isCreated = false;
		try {
			await this._backupService.CreateBackupAsync();
			isCreated = true;
		} catch (Exception ex) {
			this._logger.LogError(ex, "データベースのバックアップを作成できませんでした。");
		}

		var message = this._stringProvider.GetString(isCreated ? "Maintenance_BackupCreated" : "Maintenance_BackupCreateError");
		if (this.DisposeState != DisposeState.NotDisposed) {
			this._notificationService.Notify(isCreated ? AppNotification.Success(message) : AppNotification.Error(message));
			return;
		}
		(isCreated ? this.SuccessMessage : this.ErrorMessage).Value = message;
		this.IsBusy.Value = false;
		await this.ReloadAsync();
	}

	/// <summary>
	/// バックアップを復元できるか確かめ、次の起動での復元を予約します。
	/// </summary>
	/// <param name="item">復元するバックアップの行。</param>
	/// <returns>予約できた場合は <c>true</c>（続けてアプリを再起動してください）。復元できない場合や、確認中に画面が閉じられた場合は <c>false</c>。</returns>
	public async Task<bool> ReserveRestoreAsync(DatabaseBackupItem item) {
		this.ClearMessages();
		this.IsBusy.Value = true;
		var errorKey = await this.TryReserveRestoreAsync(item.Backup);
		if (this.DisposeState != DisposeState.NotDisposed) {
			return false;
		}
		this.IsBusy.Value = false;
		if (errorKey is null) {
			return true;
		}
		this.ErrorMessage.Value = this._stringProvider.GetString(errorKey);
		return false;
	}

	/// <summary>
	/// バックアップを確かめ、問題が無ければ復元を予約します。確認中に画面が閉じられた場合は予約しません。
	/// </summary>
	/// <param name="backup">復元するバックアップ。</param>
	/// <returns>復元できない場合は、理由を表すメッセージのリソースキー。それ以外は <c>null</c>。</returns>
	private async Task<string?> TryReserveRestoreAsync(DatabaseBackupFile backup) {
		switch (await this._restoreService.CheckAsync(backup)) {
			case DatabaseBackupCheckResult.Unreadable:
				return "Maintenance_RestoreUnreadableError";
			case DatabaseBackupCheckResult.TooNew:
				return "Maintenance_RestoreTooNewError";
		}
		if (this.DisposeState != DisposeState.NotDisposed) {
			return null;
		}
		try {
			this._restoreService.Reserve(backup);
			return null;
		} catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) {
			this._logger.LogError(ex, "データベースの復元を予約できませんでした。");
			return "Maintenance_RestoreReserveError";
		}
	}

	/// <summary>
	/// バックアップをごみ箱へ移動し、一覧を読み込み直します。UI スレッドで呼び出してください。
	/// </summary>
	/// <param name="item">削除するバックアップの行。</param>
	/// <returns>非同期タスク。</returns>
	public async Task DeleteAsync(DatabaseBackupItem item) {
		this.ClearMessages();
		if (this._backupService.MoveToRecycleBin(item.Backup)) {
			this._logger.LogInformation("データベースのバックアップをごみ箱へ移動しました: {FilePath}", item.Backup.FilePath);
		} else {
			this._logger.LogWarning("データベースのバックアップをごみ箱へ移動できませんでした: {FilePath}", item.Backup.FilePath);
			this.ErrorMessage.Value = this._stringProvider.GetString("Maintenance_BackupDeleteError");
		}
		await this.ReloadAsync();
	}

	/// <summary>
	/// 前の操作の結果のメッセージを消します。
	/// </summary>
	private void ClearMessages() {
		this.ErrorMessage.Value = string.Empty;
		this.SuccessMessage.Value = string.Empty;
	}

	/// <summary>
	/// 一覧を取得して表示に反映します。取得に失敗した場合は、表示中の一覧を残してエラーを表示します。
	/// </summary>
	/// <returns>非同期タスク。</returns>
	private async Task ReloadAsync() {
		this.IsLoading.Value = true;
		IReadOnlyList<DatabaseBackupFile>? backups = null;
		try {
			backups = await Task.Run(this._backupService.GetBackups);
		} catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) {
			this._logger.LogError(ex, "データベースのバックアップの一覧を取得できませんでした。");
		}

		// 読み込み中にウィンドウが閉じられた場合、破棄済みのプロパティへの書き込みは例外になる
		if (this.DisposeState != DisposeState.NotDisposed) {
			return;
		}
		if (backups is null) {
			this.ErrorMessage.Value = this._stringProvider.GetString("Maintenance_BackupLoadError");
		} else {
			this.Apply(backups);
		}
		this.IsLoading.Value = false;
	}

	/// <summary>
	/// 取得した一覧を表示用の行と件数にします。
	/// </summary>
	/// <param name="backups">バックアップの一覧。</param>
	private void Apply(IReadOnlyList<DatabaseBackupFile> backups) {
		this.Items.Value = [.. backups.Select(this.CreateItem)];
		this.IsEmpty.Value = backups.Count == 0;
		this.SummaryText.Value = backups.Count == 0
			? string.Empty
			: this._stringProvider.GetPluralString(
				"Maintenance_BackupSummary",
				backups.Count,
				backups.Count.ToString("N0", CultureInfo.CurrentCulture),
				StringUtility.LongToFileSize(backups.Sum(x => x.FileSize)));
	}

	/// <summary>
	/// バックアップを表示用の行にします。
	/// </summary>
	/// <param name="backup">バックアップ。</param>
	/// <returns>表示用の行。</returns>
	private DatabaseBackupItem CreateItem(DatabaseBackupFile backup) {
		var createdAtText = backup.CreatedAt.ToString("g", CultureInfo.CurrentCulture);
		return new DatabaseBackupItem(
			backup,
			createdAtText,
			this._stringProvider.GetString("Maintenance_BackupDetailFormat", this.GetKindText(backup.Kind), backup.DatabaseVersion),
			StringUtility.LongToFileSize(backup.FileSize),
			this._stringProvider.GetString("Maintenance_RestoreBackupNameFormat", createdAtText),
			this._stringProvider.GetString("Maintenance_DeleteBackupNameFormat", createdAtText));
	}

	/// <summary>
	/// バックアップが作られたきっかけの表示を取得します。
	/// </summary>
	/// <param name="kind">作られたきっかけ。</param>
	/// <returns>表示する文字列。</returns>
	private string GetKindText(DatabaseBackupKind kind) {
		return this._stringProvider.GetString(kind switch {
			DatabaseBackupKind.Manual => "Maintenance_BackupKind_Manual",
			DatabaseBackupKind.BeforeRestore => "Maintenance_BackupKind_BeforeRestore",
			_ => "Maintenance_BackupKind_BeforeUpdate"
		});
	}
}

/// <summary>
/// メンテナンス画面のバックアップ一覧の 1 行。
/// </summary>
/// <param name="Backup">バックアップ。</param>
/// <param name="CreatedAtText">作成日時の表示。</param>
/// <param name="DetailText">作られたきっかけと、データベースのバージョンの表示。</param>
/// <param name="FileSizeText">ファイルサイズの表示。</param>
/// <param name="RestoreAccessibleName">復元ボタンの読み上げ用の名前（どのバックアップの復元かが分かるもの）。</param>
/// <param name="DeleteAccessibleName">削除ボタンの読み上げ用の名前（どのバックアップの削除かが分かるもの）。</param>
public sealed record DatabaseBackupItem(
	DatabaseBackupFile Backup,
	string CreatedAtText,
	string DetailText,
	string FileSizeText,
	string RestoreAccessibleName,
	string DeleteAccessibleName);