using System.Globalization;
using MediaDeck.Common.Base;
using MediaDeck.Common.Utilities;
using MediaDeck.Composition.Interfaces;
using MediaDeck.Composition.Interfaces.Services;
using MediaDeck.Composition.Objects;
using MediaDeck.Composition.Stores.Config.Model;
using MediaDeck.Core.Services.ThumbnailFolder;
using Microsoft.Extensions.Logging;

namespace MediaDeck.ViewModels.Tools;

/// <summary>
/// メンテナンス画面の、未使用のサムネイルの削除の ViewModel。
/// </summary>
[Inject(InjectServiceLifetime.Transient)]
public class UnusedThumbnailMaintenanceViewModel : ViewModelBase {
	private readonly UnusedThumbnailService _unusedThumbnailService;
	private readonly PathConfigModel _pathConfig;
	private readonly IAppNotificationService _notificationService;
	private readonly IStringProvider _stringProvider;
	private readonly ILogger<UnusedThumbnailMaintenanceViewModel> _logger;
	private IReadOnlyList<UnusedThumbnail> _unusedThumbnails = [];

	/// <summary>
	/// <see cref="UnusedThumbnailMaintenanceViewModel"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="unusedThumbnailService">未使用のサムネイルを探して削除するサービス。</param>
	/// <param name="pathConfig">パスの設定。</param>
	/// <param name="notificationService">画面を閉じたあとに結果を伝えるための通知サービス。</param>
	/// <param name="stringProvider">文字列リソース。</param>
	/// <param name="logger">ロガー。</param>
	public UnusedThumbnailMaintenanceViewModel(
		UnusedThumbnailService unusedThumbnailService,
		PathConfigModel pathConfig,
		IAppNotificationService notificationService,
		IStringProvider stringProvider,
		ILogger<UnusedThumbnailMaintenanceViewModel> logger) {
		this._unusedThumbnailService = unusedThumbnailService;
		this._pathConfig = pathConfig;
		this._notificationService = notificationService;
		this._stringProvider = stringProvider;
		this._logger = logger;
		this.IsBusy = new BindableReactiveProperty<bool>(false).AddTo(this.CompositeDisposable);
		this.CanDelete = new BindableReactiveProperty<bool>(false).AddTo(this.CompositeDisposable);
		this.SummaryText = new BindableReactiveProperty<string>(string.Empty).AddTo(this.CompositeDisposable);
		this.SuccessMessage = new BindableReactiveProperty<string>(string.Empty).AddTo(this.CompositeDisposable);
		this.ErrorMessage = new BindableReactiveProperty<string>(string.Empty).AddTo(this.CompositeDisposable);
		this.FindCommand = this.IsBusy.Select(x => !x).ToReactiveCommand().AddTo(this.CompositeDisposable);
		// 画面を閉じると購読が解除され、調べている途中でもやめる
		this.FindCommand.SubscribeAwait(async (_, ct) => await this.FindAsync(ct), AwaitOperation.Sequential).AddTo(this.CompositeDisposable);
	}

	/// <summary>
	/// 調べている途中か、削除している途中かどうかを取得します。
	/// </summary>
	public BindableReactiveProperty<bool> IsBusy {
		get;
	}

	/// <summary>
	/// 削除できる未使用のサムネイルが見つかっているかどうかを取得します。
	/// </summary>
	public BindableReactiveProperty<bool> CanDelete {
		get;
	}

	/// <summary>
	/// 調べた結果（件数と合計サイズ）の表示を取得します。まだ調べていない場合は空です。
	/// </summary>
	public BindableReactiveProperty<string> SummaryText {
		get;
	}

	/// <summary>
	/// 削除できたことを伝えるメッセージを取得します。伝えることが無い場合は空です。
	/// </summary>
	public BindableReactiveProperty<string> SuccessMessage {
		get;
	}

	/// <summary>
	/// 直近の操作のエラーメッセージを取得します。エラーが無い場合は空です。
	/// </summary>
	public BindableReactiveProperty<string> ErrorMessage {
		get;
	}

	/// <summary>
	/// 未使用のサムネイルを調べるコマンドを取得します。
	/// </summary>
	public ReactiveCommand FindCommand {
		get;
	}

	/// <summary>
	/// 削除の前に確認する内容を取得します。
	/// </summary>
	public string DeleteConfirmationText {
		get {
			var content = this._stringProvider.GetString("Maintenance_DeleteUnusedThumbnailsDialog_Content");
			// 前の保存先にデータベースが残っていて今も使われていると、そちらで使用中のサムネイルも未使用に見える
			return this._pathConfig.KeepsPreviousThumbnails.Value
				? $"{content}{Environment.NewLine}{Environment.NewLine}{this._stringProvider.GetString("Maintenance_DeleteUnusedThumbnailsDialog_PreviousFolderWarning")}"
				: content;
		}
	}

	/// <summary>
	/// 未使用のサムネイルを調べ、件数と合計サイズを表示します。
	/// </summary>
	/// <param name="cancellationToken">画面を閉じたときにやめるためのキャンセルトークン。</param>
	/// <returns>調べ終わると完了するタスク。</returns>
	public async Task FindAsync(CancellationToken cancellationToken = default) {
		this.Begin();
		IReadOnlyList<UnusedThumbnail>? thumbnails = null;
		try {
			thumbnails = await this._unusedThumbnailService.FindAsync(cancellationToken);
		} catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) {
			return;
		} catch (Exception ex) {
			this._logger.LogError(ex, "未使用のサムネイルを調べられませんでした。");
		}
		if (this.DisposeState != DisposeState.NotDisposed) {
			return;
		}
		if (thumbnails is null) {
			this.ErrorMessage.Value = this._stringProvider.GetString("Maintenance_UnusedThumbnailFindError");
		} else {
			this._unusedThumbnails = thumbnails;
			this.CanDelete.Value = thumbnails.Count > 0;
			this.SummaryText.Value = thumbnails.Count == 0
				? this._stringProvider.GetString("Maintenance_UnusedThumbnailNone")
				: this._stringProvider.GetPluralString(
					"Maintenance_UnusedThumbnailSummary",
					thumbnails.Count,
					thumbnails.Count.ToString("N0", CultureInfo.CurrentCulture),
					StringUtility.LongToFileSize(thumbnails.Sum(x => x.FileSize)));
		}
		this.IsBusy.Value = false;
	}

	/// <summary>
	/// 見つかっている未使用のサムネイルを削除し、結果をメッセージで伝えます。
	/// 削除中に画面が閉じられた場合も削除は続け、結果は通知で伝えます。
	/// </summary>
	/// <returns>削除が終わると完了するタスク。</returns>
	public async Task DeleteAsync() {
		if (this.IsBusy.Value || !this.CanDelete.Value) {
			return;
		}
		var thumbnails = this._unusedThumbnails;
		this.Begin();
		var isDeleted = false;
		try {
			isDeleted = await this._unusedThumbnailService.DeleteAsync(thumbnails);
		} catch (Exception ex) {
			this._logger.LogError(ex, "未使用のサムネイルの削除に失敗しました。");
		}

		var message = this._stringProvider.GetString(isDeleted ? "Maintenance_UnusedThumbnailDeleted" : "Maintenance_UnusedThumbnailDeleteError");
		if (this.DisposeState != DisposeState.NotDisposed) {
			this._notificationService.Notify(isDeleted ? AppNotification.Success(message) : AppNotification.Error(message));
			return;
		}
		(isDeleted ? this.SuccessMessage : this.ErrorMessage).Value = message;
		this.IsBusy.Value = false;
	}

	/// <summary>
	/// 前の結果を消して、操作中にします。
	/// </summary>
	private void Begin() {
		this.IsBusy.Value = true;
		this._unusedThumbnails = [];
		this.CanDelete.Value = false;
		this.SummaryText.Value = string.Empty;
		this.SuccessMessage.Value = string.Empty;
		this.ErrorMessage.Value = string.Empty;
	}
}