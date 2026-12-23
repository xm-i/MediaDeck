using System.Globalization;
using MediaDeck.Common.Base;
using MediaDeck.Common.Utilities;
using MediaDeck.Composition.Interfaces;
using MediaDeck.Core.Services.Database;
using Microsoft.Extensions.Logging;

namespace MediaDeck.ViewModels.Tools;

/// <summary>
/// メンテナンス画面の、データベース更新前のバックアップの一覧と削除の ViewModel。
/// </summary>
[Inject(InjectServiceLifetime.Transient)]
public class DatabaseBackupsViewModel : ViewModelBase {
	private readonly DatabaseBackupService _backupService;
	private readonly IStringProvider _stringProvider;
	private readonly ILogger<DatabaseBackupsViewModel> _logger;

	/// <summary>
	/// <see cref="DatabaseBackupsViewModel"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="backupService">バックアップの一覧取得と削除を行うサービス。</param>
	/// <param name="stringProvider">文字列リソース。</param>
	/// <param name="logger">ロガー。</param>
	public DatabaseBackupsViewModel(DatabaseBackupService backupService, IStringProvider stringProvider, ILogger<DatabaseBackupsViewModel> logger) {
		this._backupService = backupService;
		this._stringProvider = stringProvider;
		this._logger = logger;
		this.IsLoading = new BindableReactiveProperty<bool>(false).AddTo(this.CompositeDisposable);
		this.IsEmpty = new BindableReactiveProperty<bool>(false).AddTo(this.CompositeDisposable);
		this.ErrorMessage = new BindableReactiveProperty<string>(string.Empty).AddTo(this.CompositeDisposable);
		this.SummaryText = new BindableReactiveProperty<string>(string.Empty).AddTo(this.CompositeDisposable);
		this.Items = new BindableReactiveProperty<IReadOnlyList<DatabaseBackupItem>>([]).AddTo(this.CompositeDisposable);
		this.RefreshCommand = new ReactiveCommand().AddTo(this.CompositeDisposable);
		this.RefreshCommand.SubscribeAwait(async (_, _) => await this.LoadAsync(), AwaitOperation.Drop).AddTo(this.CompositeDisposable);
	}

	/// <summary>
	/// 一覧を読み込み中かどうかを取得します。
	/// </summary>
	public BindableReactiveProperty<bool> IsLoading {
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
	/// バックアップの一覧を読み込んで表示を更新します。
	/// </summary>
	/// <returns>非同期タスク。</returns>
	public async Task LoadAsync() {
		this.ErrorMessage.Value = string.Empty;
		await this.ReloadAsync();
	}

	/// <summary>
	/// バックアップをごみ箱へ移動し、一覧を読み込み直します。UI スレッドで呼び出してください。
	/// </summary>
	/// <param name="item">削除するバックアップの行。</param>
	/// <returns>非同期タスク。</returns>
	public async Task DeleteAsync(DatabaseBackupItem item) {
		this.ErrorMessage.Value = string.Empty;
		if (this._backupService.MoveToRecycleBin(item.Backup)) {
			this._logger.LogInformation("データベースのバックアップをごみ箱へ移動しました: {FilePath}", item.Backup.FilePath);
		} else {
			this._logger.LogWarning("データベースのバックアップをごみ箱へ移動できませんでした: {FilePath}", item.Backup.FilePath);
			this.ErrorMessage.Value = this._stringProvider.GetString("Maintenance_BackupDeleteError");
		}
		await this.ReloadAsync();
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
			this._stringProvider.GetString("Maintenance_BackupVersionFormat", backup.DatabaseVersion),
			StringUtility.LongToFileSize(backup.FileSize),
			this._stringProvider.GetString("Maintenance_DeleteBackupNameFormat", createdAtText));
	}
}

/// <summary>
/// メンテナンス画面のバックアップ一覧の 1 行。
/// </summary>
/// <param name="Backup">バックアップ。</param>
/// <param name="CreatedAtText">作成日時の表示。</param>
/// <param name="VersionText">データベースのバージョンの表示。</param>
/// <param name="FileSizeText">ファイルサイズの表示。</param>
/// <param name="DeleteAccessibleName">削除ボタンの読み上げ用の名前（どのバックアップの削除かが分かるもの）。</param>
public sealed record DatabaseBackupItem(DatabaseBackupFile Backup, string CreatedAtText, string VersionText, string FileSizeText, string DeleteAccessibleName);