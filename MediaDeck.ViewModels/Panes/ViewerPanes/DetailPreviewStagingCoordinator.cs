using MediaDeck.Composition.Interfaces.MediaItemTypes.ViewModels;

namespace MediaDeck.ViewModels.Panes.ViewerPanes;

/// <summary>
/// 詳細ビューアの段階的プレビュー表示において、View 側が実行すべきアクションを表します。
/// </summary>
/// <param name="CancelTimer">昇格待機タイマーをキャンセルするかどうか。</param>
/// <param name="StartTimer">昇格待機タイマーを開始するかどうか。</param>
/// <param name="UpdateThumbnail">共通サムネイル層の表示を更新するかどうか。</param>
/// <param name="ThumbnailItem">共通サムネイル層に表示するアイテム（クリア時は null）。</param>
/// <param name="ClearPromotedPreview">昇格済み本プレビューをクリアするかどうか。</param>
/// <param name="PromoteItem">本プレビューへ昇格して表示するアイテム（昇格しない場合は null）。</param>
public readonly record struct DetailPreviewAction(
	bool CancelTimer,
	bool StartTimer,
	bool UpdateThumbnail,
	IMediaItemViewModel? ThumbnailItem,
	bool ClearPromotedPreview,
	IMediaItemViewModel? PromoteItem) {
	/// <summary>
	/// 何も行わないアクションを表します。
	/// </summary>
	public static DetailPreviewAction None {
		get {
			return default;
		}
	}
}

/// <summary>
/// 詳細ビューアで選択変更直後に 300px サムネイルを即表示し、操作停止後に本プレビューへ昇格させる状態遷移を管理します。
/// </summary>
public sealed class DetailPreviewStagingCoordinator {
	/// <summary>
	/// 選択変更が停止してから本プレビューへ昇格するまでの既定の待機時間。
	/// </summary>
	public static readonly TimeSpan DefaultPromotionDelay = TimeSpan.FromMilliseconds(150);

	/// <summary>
	/// 現在選択されているアイテムを取得します。
	/// </summary>
	public IMediaItemViewModel? CurrentItem {
		get;
		private set;
	}

	/// <summary>
	/// 本プレビューへ昇格済みのアイテムを取得します。
	/// </summary>
	public IMediaItemViewModel? PromotedItem {
		get;
		private set;
	}

	/// <summary>
	/// 現在サムネイルのみ表示して本プレビューへの昇格を待機中かどうかを取得します。
	/// </summary>
	public bool IsStaging {
		get {
			return this.CurrentItem != null && !ReferenceEquals(this.PromotedItem, this.CurrentItem);
		}
	}

	/// <summary>
	/// 表示対象のアイテムが選択されたときの状態遷移を行い、実行すべきアクションを返します。
	/// </summary>
	/// <param name="item">選択されたアイテム。選択解除時は null。</param>
	/// <param name="forceImmediate">デバウンスを待たずに即座に本プレビューへ昇格するかどうか。</param>
	/// <returns>View が実行すべきアクション。</returns>
	public DetailPreviewAction Select(IMediaItemViewModel? item, bool forceImmediate = false) {
		if (item == null) {
			if (this.CurrentItem == null && this.PromotedItem == null) {
				return new DetailPreviewAction(
					CancelTimer: true,
					StartTimer: false,
					UpdateThumbnail: false,
					ThumbnailItem: null,
					ClearPromotedPreview: false,
					PromoteItem: null);
			}
			return this.Reset();
		}

		if (ReferenceEquals(this.CurrentItem, item)) {
			if (forceImmediate && this.IsStaging) {
				return this.PromoteImmediately();
			}
			return DetailPreviewAction.None;
		}

		var isInitial = this.CurrentItem == null;
		this.CurrentItem = item;

		if (forceImmediate || isInitial) {
			this.PromotedItem = item;
			return new DetailPreviewAction(
				CancelTimer: true,
				StartTimer: false,
				UpdateThumbnail: true,
				ThumbnailItem: item,
				ClearPromotedPreview: false,
				PromoteItem: item);
		}

		this.PromotedItem = null;
		return new DetailPreviewAction(
			CancelTimer: true,
			StartTimer: true,
			UpdateThumbnail: true,
			ThumbnailItem: item,
			ClearPromotedPreview: true,
			PromoteItem: null);
	}

	/// <summary>
	/// 昇格待機タイマーが満了したときの状態遷移を行い、実行すべきアクションを返します。
	/// </summary>
	/// <returns>View が実行すべきアクション。</returns>
	public DetailPreviewAction OnTimerElapsed() {
		if (!this.IsStaging) {
			return DetailPreviewAction.None;
		}

		this.PromotedItem = this.CurrentItem;
		return new DetailPreviewAction(
			CancelTimer: false,
			StartTimer: false,
			UpdateThumbnail: false,
			ThumbnailItem: null,
			ClearPromotedPreview: false,
			PromoteItem: this.CurrentItem);
	}

	/// <summary>
	/// 待機中のプレビューをタイマー満了を待たずに即座に本プレビューへ昇格させます。
	/// </summary>
	/// <returns>View が実行すべきアクション。</returns>
	public DetailPreviewAction PromoteImmediately() {
		if (!this.IsStaging) {
			return DetailPreviewAction.None;
		}

		this.PromotedItem = this.CurrentItem;
		return new DetailPreviewAction(
			CancelTimer: true,
			StartTimer: false,
			UpdateThumbnail: false,
			ThumbnailItem: null,
			ClearPromotedPreview: false,
			PromoteItem: this.CurrentItem);
	}

	/// <summary>
	/// 状態を初期化し、タイマー・サムネイル・本プレビューをすべてクリアするアクションを返します。
	/// </summary>
	/// <returns>View が実行すべきアクション。</returns>
	public DetailPreviewAction Reset() {
		this.CurrentItem = null;
		this.PromotedItem = null;
		return new DetailPreviewAction(
			CancelTimer: true,
			StartTimer: false,
			UpdateThumbnail: true,
			ThumbnailItem: null,
			ClearPromotedPreview: true,
			PromoteItem: null);
	}
}