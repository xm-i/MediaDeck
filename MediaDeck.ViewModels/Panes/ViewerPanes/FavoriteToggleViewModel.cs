using System.Globalization;
using MediaDeck.Common.Base;
using MediaDeck.Composition.Interfaces;
using MediaDeck.Composition.Interfaces.MediaItemTypes.Models;
using MediaDeck.Composition.Interfaces.Services;
using MediaDeck.Composition.Objects;
using MediaDeck.Core.Models.Files;
using Microsoft.Extensions.Logging;

namespace MediaDeck.ViewModels.Panes.ViewerPanes;

/// <summary>
/// ファイルをお気に入りに追加する・お気に入りから外す操作の ViewModel。
/// 一覧のハート、詳細ペインのハート、右クリックメニューのどこから操作しても押した順に保存されるよう、タブごとに 1 つだけ作ります。
/// </summary>
[Inject(InjectServiceLifetime.Scoped)]
public class FavoriteToggleViewModel : ViewModelBase {
	private readonly Subject<FavoriteRequest> _requests = new();
	private readonly MediaItemFavoriteEditor _favoriteEditor;
	private readonly IAppNotificationService _notificationService;
	private readonly IStringProvider _stringProvider;
	private readonly ILogger<FavoriteToggleViewModel> _logger;

	/// <summary>
	/// <see cref="FavoriteToggleViewModel"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="favoriteEditor">お気に入りをまとめて変更するクラス。</param>
	/// <param name="notificationService">保存の失敗を知らせる通知サービス。</param>
	/// <param name="stringProvider">文字列プロバイダー。</param>
	/// <param name="logger">ロガー。</param>
	public FavoriteToggleViewModel(
		MediaItemFavoriteEditor favoriteEditor,
		IAppNotificationService notificationService,
		IStringProvider stringProvider,
		ILogger<FavoriteToggleViewModel> logger) {
		this._favoriteEditor = favoriteEditor;
		this._notificationService = notificationService;
		this._stringProvider = stringProvider;
		this._logger = logger;
		this._requests.AddTo(this.CompositeDisposable);

		// 保存を待たずに次の操作ができるため、押した順に 1 つずつ保存する
		this._requests
			.SubscribeAwait(async (request, _) => await this.SaveAsync(request), AwaitOperation.Sequential)
			.AddTo(this.CompositeDisposable);
	}

	/// <summary>
	/// 押すたびに、お気に入りに追加する・外すを切り替えます。お気に入りでないファイルが混ざっている場合は、すべて追加します。
	/// 保存の完了は待ちません。
	/// </summary>
	/// <param name="files">対象のファイル。</param>
	public void Toggle(IReadOnlyCollection<IMediaItemModel> files) {
		this.Request(files, null);
	}

	/// <summary>
	/// キー操作で、お気に入りに追加する・外すを切り替え、画面に出す結果を返します。保存の完了は待ちません。
	/// 結果の表示と保存する内容が食い違わないよう、追加するか外すかは、押した時点の状態で決めます。
	/// </summary>
	/// <param name="files">対象のファイル。</param>
	/// <returns>画面に出す結果。対象のファイルがない場合は <c>null</c>。</returns>
	public RateFeedback? ToggleByShortcut(IReadOnlyCollection<IMediaItemModel> files) {
		ArgumentNullException.ThrowIfNull(files);
		if (files.Count == 0) {
			return null;
		}
		var isFavorite = !MediaItemFavoriteSummary.Create([.. files]).IsAll;
		this.Set(files, isFavorite);
		var text = this._stringProvider.GetString(isFavorite ? "FavoriteShortcut_Added" : "FavoriteShortcut_Removed");
		if (files.Count > 1) {
			text = this._stringProvider.FormatParenthesized(
				text,
				this._stringProvider.GetPluralString("Common_ItemCountFormat", files.Count, files.Count.ToString("N0", CultureInfo.CurrentCulture)));
		}
		return new(text, null, text);
	}

	/// <summary>
	/// 指定したファイルすべてを、お気に入りに追加するか、お気に入りから外します。保存の完了は待ちません。
	/// </summary>
	/// <param name="files">対象のファイル。</param>
	/// <param name="isFavorite">お気に入りに追加する場合は <c>true</c>、外す場合は <c>false</c>。</param>
	public void Set(IReadOnlyCollection<IMediaItemModel> files, bool isFavorite) {
		this.Request(files, isFavorite);
	}

	/// <summary>
	/// 保存を予約します。対象のファイルは呼び出した時点のものに固定するため、直後に選択が変わっても影響しません。
	/// </summary>
	/// <param name="files">対象のファイル。</param>
	/// <param name="isFavorite">お気に入りにするかどうか。切り替える場合は <c>null</c>。</param>
	private void Request(IReadOnlyCollection<IMediaItemModel> files, bool? isFavorite) {
		ArgumentNullException.ThrowIfNull(files);
		if (files.Count > 0) {
			this._requests.OnNext(new([.. files], isFavorite));
		}
	}

	/// <summary>
	/// お気に入りを保存します。失敗した場合は利用者に知らせ、続けて操作された分の保存は止めません。
	/// </summary>
	/// <param name="request">保存する内容。</param>
	/// <returns>保存の完了を表すタスク。</returns>
	private async Task SaveAsync(FavoriteRequest request) {
		// 続けて 2 回押したときに元へ戻るよう、前の保存が終わってから今の値を見て決める
		var isFavorite = request.IsFavorite ?? !MediaItemFavoriteSummary.Create(request.Files).IsAll;
		try {
			await this._favoriteEditor.SetFavoriteAsync(request.Files, isFavorite);
		} catch (Exception ex) {
			this._logger.LogError(ex, "お気に入りの保存に失敗しました。Count={Count}, IsFavorite={IsFavorite}", request.Files.Length, isFavorite);
			this._notificationService.Notify(AppNotification.Error(
				this._stringProvider.GetString("Favorite_SaveFailed_Message"),
				this._stringProvider.GetString("UiAction_Error_Title")));
		}
	}

	/// <summary>
	/// 保存待ちの操作。
	/// </summary>
	/// <param name="Files">操作した時点で対象だったファイル。</param>
	/// <param name="IsFavorite">お気に入りにするかどうか。切り替える場合は <c>null</c>。</param>
	private readonly record struct FavoriteRequest(IMediaItemModel[] Files, bool? IsFavorite);
}