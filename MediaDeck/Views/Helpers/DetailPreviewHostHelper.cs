using MediaDeck.Common.Base;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces.MediaItemTypes.Models;
using MediaDeck.Composition.Interfaces.MediaItemTypes.ViewModels;
using MediaDeck.Composition.Objects;
using MediaDeck.MediaItemTypes.Base.Models;
using MediaDeck.MediaItemTypes.UI.Base.Controls;
using MediaDeck.MediaItemTypes.UI.Base.Views;
using MediaDeck.ViewModels.Panes.ViewerPanes;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media.Imaging;

using MediaItemUserControlBase = MediaDeck.MediaItemTypes.UI.Base.Views.UserControlBase<MediaDeck.Composition.Interfaces.MediaItemTypes.ViewModels.IMediaItemViewModel>;

namespace MediaDeck.Views.Helpers;

/// <summary>
/// プレビュー再描画の要否を判定するための状態スナップショット。
/// </summary>
internal readonly record struct PreviewStateSnapshot(
	bool Exists,
	FileHealthStatus HealthStatus,
	bool IsCloudOnly,
	string? ErrorMessage,
	string? ThumbnailFilePath,
	DateTime ModifiedTime,
	long FileSize,
	ComparableSize? Resolution);

/// <summary>
/// 詳細ビューアと詳細ペインのプレビューで共通利用する、プレビュー要素の生成・段階表示・切り替え処理。
/// </summary>
internal static class DetailPreviewHostHelper {
	/// <summary>
	/// プレビュー再描画の要否を判定するための状態スナップショットを作成します。
	/// </summary>
	/// <param name="model">対象のメディアアイテムモデル。</param>
	/// <returns>現在のプレビュー関連状態スナップショット。</returns>
	public static PreviewStateSnapshot CreateSnapshot(IMediaItemModel model) {
		return new PreviewStateSnapshot(
			model.Exists,
			model.HealthStatus,
			model.IsCloudOnly,
			model.ErrorMessage,
			model.ThumbnailFilePath,
			model.ModifiedTime,
			model.FileSize,
			model.Resolution);
	}

	/// <summary>
	/// ステージング待機中からプール上のプレビューコントロール自身で 300px 表示を行えるメディア種別かどうかを判定します。
	/// すべてのメディア種別で 0ms 時点から最終レイアウト枠を確定させ、高さのかくつきや二重サムネイルを防ぎます。
	/// </summary>
	/// <param name="mediaType">メディア種別。</param>
	/// <returns>自前で段階表示を行える場合は <c>true</c>。</returns>
	public static bool SupportsDeferredPreview(MediaType mediaType) {
		return mediaType is MediaType.Video
			or MediaType.Image
			or MediaType.Archive
			or MediaType.Pdf
			or MediaType.FolderGroup
			or MediaType.Unknown;
	}

	/// <summary>
	/// 指定されたメディアアイテムの ViewModel またはサムネイルプロパティが破棄済みかどうかを判定します。
	/// </summary>
	/// <param name="item">確認対象のメディアアイテム ViewModel。</param>
	/// <returns>破棄済みの場合は <c>true</c>。</returns>
	public static bool IsMediaItemDisposed(IMediaItemViewModel item) {
		return item is IDisposableBase { DisposeState: not DisposeState.NotDisposed }
			|| item.ThumbnailFilePath.IsCompletedOrDisposed
			|| item.LargeThumbnailFilePath.IsCompletedOrDisposed;
	}

	/// <summary>
	/// 指定されたメディア種別に対応するプレビュー要素をテンプレートセレクタから生成します。
	/// </summary>
	/// <param name="file">対象のファイル ViewModel。</param>
	/// <param name="container">テンプレート選択時のコンテナ。</param>
	/// <param name="localResources">フォールバック検索するローカルリソース辞書。</param>
	/// <returns>生成されたプレビュー要素。</returns>
	public static FrameworkElement CreatePreviewElement(IMediaItemViewModel file, DependencyObject container, ResourceDictionary? localResources = null) {
		var selector = (Application.Current.Resources.TryGetValue("MediaItemDetailTplSel", out var appRes) ? appRes as DataTemplateSelector : null)
			?? (localResources is not null && localResources.TryGetValue("MediaItemDetailTplSel", out var res) ? res as DataTemplateSelector : null);

		var template = selector?.SelectTemplate(file, container);
		return template?.LoadContent() as FrameworkElement ?? new Grid();
	}

	/// <summary>
	/// 共通サムネイル層に 300px サムネイルを表示します。
	/// </summary>
	/// <param name="target">表示先の Image コントロール。透明な部分の下に模様を敷くため、<see cref="Border"/> で囲んでおきます。</param>
	/// <param name="item">表示対象のファイル ViewModel。null または破棄済みの場合はクリアします。</param>
	public static void SetQuickThumbnail(Image target, IMediaItemViewModel? item) {
		SetThumbnail(target, target.Parent as Border, item);
	}

	/// <summary>
	/// 指定した Image コントロールに 300px サムネイルを表示し、透明部分の背景模様も更新します。
	/// </summary>
	/// <param name="target">表示先の Image コントロール。</param>
	/// <param name="backdrop">透明部分の背景模様を設定する枠。不要な場合は <see langword="null"/>。</param>
	/// <param name="item">表示対象のファイル ViewModel。null または破棄済みの場合はクリアします。</param>
	public static void SetThumbnail(Image target, Border? backdrop, IMediaItemViewModel? item) {
		if (item == null || IsMediaItemDisposed(item)) {
			ClearQuickThumbnail(target);
			return;
		}

		var thumbPlan = DetailImageLoadPlanner.CreateThumbnailPlan(
			item.ThumbnailFilePath.Value,
			item.FileModel.ThumbnailSize,
			(int?)item.FileModel.Resolution?.Width,
			(int?)item.FileModel.Resolution?.Height);

		if (!Uri.TryCreate(thumbPlan.Uri, UriKind.Absolute, out var uri)) {
			ClearQuickThumbnail(target);
			return;
		}

		var bitmap = new BitmapImage {
			DecodePixelType = DecodePixelType.Physical,
		};
		if (thumbPlan.DecodePixelWidth > 0) {
			bitmap.DecodePixelWidth = thumbPlan.DecodePixelWidth;
		}
		if (thumbPlan.DecodePixelHeight > 0) {
			bitmap.DecodePixelHeight = thumbPlan.DecodePixelHeight;
		}
		bitmap.UriSource = uri;

		if (backdrop is not null) {
			TransparencyBackground.SetThumbnailPath(backdrop, item.ThumbnailFilePath.Value);
		}
		target.Source = bitmap;
		target.Visibility = Visibility.Visible;
	}

	/// <summary>
	/// 共通サムネイル層の表示をクリアします。
	/// </summary>
	/// <param name="target">クリア対象の Image コントロール。</param>
	public static void ClearQuickThumbnail(Image target) {
		target.Source = null;
		target.Visibility = Visibility.Collapsed;
	}

	/// <summary>
	/// プール内のプレビュー要素を表示状態にし、対象 ViewModel を設定します。
	/// </summary>
	/// <param name="element">対象のプレビュー要素。</param>
	/// <param name="file">表示するファイル ViewModel。</param>
	public static void ActivatePreviewElement(FrameworkElement element, IMediaItemViewModel file) {
		element.Visibility = Visibility.Visible;
		if (element is MediaItemUserControlBase control) {
			if (ReferenceEquals(control.ViewModel, file)) {
				if (element is IDeferredDetailPreview deferred) {
					deferred.PromotePreview();
				}
			} else {
				control.ViewModel = file;
			}
		} else {
			element.DataContext = file;
		}
	}

	/// <summary>
	/// プール内のプレビュー要素を表示状態にし、Stage 1（300px）のみ即表示して Stage 2 を保留します。
	/// </summary>
	/// <param name="element">対象のプレビュー要素。</param>
	/// <param name="file">表示するファイル ViewModel。</param>
	public static void ActivateStagedPreviewElement(FrameworkElement element, IMediaItemViewModel file) {
		element.Visibility = Visibility.Visible;
		if (element is IDeferredDetailPreview deferred) {
			deferred.ShowStagedPreview(file);
		} else if (element is MediaItemUserControlBase control) {
			control.ViewModel = file;
		} else {
			element.DataContext = file;
		}
	}

	/// <summary>
	/// プール内のプレビュー要素から ViewModel を切り離し、非表示状態にします。
	/// </summary>
	/// <param name="element">対象のプレビュー要素。</param>
	public static void DeactivatePreviewElement(FrameworkElement element) {
		if (element is MediaItemUserControlBase control) {
			control.ViewModel = null;
		} else {
			element.ClearValue(FrameworkElement.DataContextProperty);
		}
		element.Visibility = Visibility.Collapsed;
	}

	/// <summary>
	/// 指定されたプレビュープール内の全要素を非アクティブ化し、ホストから取り除きます。
	/// </summary>
	/// <param name="host">ホスト Grid。</param>
	/// <param name="pool">クリア対象のプール。</param>
	public static void ClearPreviewPool(Grid host, DetailPreviewViewPool<MediaType, FrameworkElement> pool) {
		pool.Clear(
			DeactivatePreviewElement,
			element => host.Children.Remove(element));
	}
}