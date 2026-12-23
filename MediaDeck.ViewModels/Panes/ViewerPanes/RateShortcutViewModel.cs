using System.Globalization;
using MediaDeck.Common.Base;
using MediaDeck.Common.Utilities;
using MediaDeck.Composition.Interfaces;
using MediaDeck.Composition.Interfaces.MediaItemTypes.Models;
using MediaDeck.Composition.Interfaces.MediaItemTypes.ViewModels;
using MediaDeck.Composition.Interfaces.Services;
using MediaDeck.Composition.Objects;
using MediaDeck.Composition.Stores.Config.Model;
using MediaDeck.Core.Models.Files;
using Microsoft.Extensions.Logging;

namespace MediaDeck.ViewModels.Panes.ViewerPanes;

/// <summary>
/// ビューアの数字キーで評価を付ける操作の ViewModel。
/// キーから評価への変換、押した順での保存、結果の表示内容の作成、次のファイルへ進むかどうかの判断を行います。
/// 同じタブのビューアを切り替えても押した順に保存されるよう、タブごとに 1 つだけ作ります。
/// </summary>
[Inject(InjectServiceLifetime.Scoped)]
public class RateShortcutViewModel : ViewModelBase {
	/// <summary>文字キーの上にある数字キー 0 の仮想キーコード。</summary>
	private const int NumberKey0 = 0x30;

	/// <summary>テンキーの 0 の仮想キーコード。</summary>
	private const int NumberPadKey0 = 0x60;

	private readonly Subject<RateRequest> _requests = new();
	private readonly MediaItemRateEditor _rateEditor;
	private readonly UiConfigModel _uiConfig;
	private readonly IAppNotificationService _notificationService;
	private readonly IStringProvider _stringProvider;
	private readonly ILogger<RateShortcutViewModel> _logger;

	/// <summary>
	/// <see cref="RateShortcutViewModel"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="rateEditor">評価をまとめて変更するクラス。</param>
	/// <param name="uiConfig">UI 設定モデル。</param>
	/// <param name="notificationService">保存の失敗を知らせる通知サービス。</param>
	/// <param name="stringProvider">文字列プロバイダー。</param>
	/// <param name="logger">ロガー。</param>
	public RateShortcutViewModel(
		MediaItemRateEditor rateEditor,
		UiConfigModel uiConfig,
		IAppNotificationService notificationService,
		IStringProvider stringProvider,
		ILogger<RateShortcutViewModel> logger) {
		this._rateEditor = rateEditor;
		this._uiConfig = uiConfig;
		this._notificationService = notificationService;
		this._stringProvider = stringProvider;
		this._logger = logger;
		this._requests.AddTo(this.CompositeDisposable);

		// 保存を待たずに次のキーを押せるため、押した順に 1 つずつ保存する
		this._requests
			.SubscribeAwait(async (request, _) => await this.SaveAsync(request), AwaitOperation.Sequential)
			.AddTo(this.CompositeDisposable);
	}

	/// <summary>
	/// 押されたキーに対応する評価を取得します。1～5 は評価、0 は未評価で、テンキーも同じ扱いです。
	/// </summary>
	/// <param name="virtualKeyCode">押されたキーの仮想キーコード。</param>
	/// <returns>保存する評価。評価を付けるキーでない場合は <c>null</c>。</returns>
	public static int? GetRate(int virtualKeyCode) {
		var digit = virtualKeyCode >= NumberPadKey0 ? virtualKeyCode - NumberPadKey0 : virtualKeyCode - NumberKey0;
		return digit switch {
			0 => MediaItemRateSummary.Unrated,
			>= 1 and <= RateDisplayUtility.MaxRate => digit,
			_ => null
		};
	}

	/// <summary>
	/// 評価を付けたあとに、次のファイルへ進むかどうかを判断します。
	/// </summary>
	/// <param name="currentIndex">今のファイルの位置。選択がない場合は -1。</param>
	/// <param name="count">読み込み済みのファイル数。</param>
	/// <param name="isSlideshowRunning">スライドショー中（一時停止中を含む）かどうか。</param>
	/// <returns>次のファイルへ進むかどうか。</returns>
	public RateAdvance DecideAdvance(int currentIndex, int count, bool isSlideshowRunning) {
		if (!this._uiConfig.AdvanceAfterRating.Value || isSlideshowRunning || currentIndex < 0) {
			return RateAdvance.Stay;
		}
		return currentIndex < count - 1 ? RateAdvance.Next : RateAdvance.ReachedEnd;
	}

	/// <summary>
	/// 指定したファイルすべてに評価を付けます。保存の完了は待ちません。
	/// 対象のファイルは呼び出した時点のものに固定するため、直後に選択が変わっても影響しません。
	/// </summary>
	/// <param name="files">対象のファイル。</param>
	/// <param name="rate">付ける評価。</param>
	/// <param name="advance">評価を付けたあとに次のファイルへ進むかどうか。最後のファイルで進めない場合は、そのことを結果に添えます。</param>
	/// <returns>画面に出す結果。対象のファイルがない場合は <c>null</c>。</returns>
	public RateFeedback? Apply(IMediaItemViewModel[] files, int rate, RateAdvance advance = RateAdvance.Stay) {
		ArgumentNullException.ThrowIfNull(files);
		if (files.Length == 0) {
			return null;
		}
		this._requests.OnNext(new([.. files.Select(x => x.FileModel)], rate));
		return this.CreateFeedback(files.Length, rate, advance);
	}

	/// <summary>
	/// 画面に出す結果を作ります。
	/// </summary>
	/// <param name="count">対象のファイル数。</param>
	/// <param name="rate">付けた評価。</param>
	/// <param name="advance">評価を付けたあとに次のファイルへ進むかどうか。</param>
	/// <returns>画面に出す結果。</returns>
	private RateFeedback CreateFeedback(int count, int rate, RateAdvance advance) {
		var isUnrated = RateDisplayUtility.IsUnrated(rate);
		var unratedText = this._stringProvider.GetString("RateShortcut_Unrated");
		var text = this.AppendFileCount(isUnrated ? unratedText : RateDisplayUtility.ToStarsText(rate), count);
		// 星の記号は読み上げても評価の数が分かりにくいため、読み上げる文では数字にする
		var announcement = this.AppendFileCount(isUnrated ? unratedText : this._stringProvider.GetString("RateShortcut_AnnouncementFormat", rate), count);
		if (advance != RateAdvance.ReachedEnd) {
			return new(text, null, announcement);
		}
		var note = this._stringProvider.GetString("RateShortcut_LastLoadedFile");
		return new(text, note, this._stringProvider.JoinList([announcement, note]));
	}

	/// <summary>
	/// 複数のファイルに付けた場合に、件数を括弧で添えます。
	/// </summary>
	/// <param name="text">付けた評価の文字列。</param>
	/// <param name="count">対象のファイル数。</param>
	/// <returns>件数を添えた文字列。1 件の場合はそのままの文字列。</returns>
	private string AppendFileCount(string text, int count) {
		return count <= 1
			? text
			: this._stringProvider.FormatParenthesized(
				text,
				this._stringProvider.GetPluralString("Common_ItemCountFormat", count, count.ToString("N0", CultureInfo.CurrentCulture)));
	}

	/// <summary>
	/// 評価を保存します。失敗した場合は利用者に知らせ、続けて押された分の保存は止めません。
	/// </summary>
	/// <param name="request">保存する内容。</param>
	/// <returns>保存の完了を表すタスク。</returns>
	private async Task SaveAsync(RateRequest request) {
		try {
			await this._rateEditor.SetRateAsync(request.Files, request.Rate);
		} catch (Exception ex) {
			this._logger.LogError(ex, "評価の保存に失敗しました。Count={Count}, Rate={Rate}", request.Files.Length, request.Rate);
			this._notificationService.Notify(AppNotification.Error(
				this._stringProvider.GetString("RateShortcut_SaveFailed_Message"),
				this._stringProvider.GetString("UiAction_Error_Title")));
		}
	}

	/// <summary>
	/// 保存待ちの評価。
	/// </summary>
	/// <param name="Files">キーを押した時点で対象だったファイル。</param>
	/// <param name="Rate">付ける評価。</param>
	private readonly record struct RateRequest(IMediaItemModel[] Files, int Rate);
}