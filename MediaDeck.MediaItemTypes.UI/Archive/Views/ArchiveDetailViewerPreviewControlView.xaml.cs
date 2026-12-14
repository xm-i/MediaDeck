using System.Collections.Generic;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.DependencyInjection;
using MediaDeck.Composition.Interfaces.MediaItemTypes.ViewModels;
using MediaDeck.MediaItemTypes.Archive.Models;
using MediaDeck.MediaItemTypes.UI.Base.Views;
using Microsoft.Extensions.Logging;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media.Imaging;
using Windows.Storage.Streams;

namespace MediaDeck.MediaItemTypes.UI.Archive.Views;

/// <summary>
/// 詳細ビューアでのアーカイブのプレビュー。中の画像をページとしてめくれます（PageUp / PageDown・ホイール）。
/// </summary>
public sealed partial class ArchiveDetailViewerPreviewControlView : ArchiveDetailViewerPreviewControlViewUserControl, IPagedPreview {
	private readonly ArchivePageReader? _pageReader = Ioc.Default.GetService<ArchivePageReader>();
	private readonly ILogger<ArchiveDetailViewerPreviewControlView>? _logger = Ioc.Default.GetService<ILogger<ArchiveDetailViewerPreviewControlView>>();
	private CancellationTokenSource? _loadCts;
	private List<string> _pages = [];
	private string? _filePath;
	private int _pageIndex;
	private int _wheelDeltaAccumulator;

	/// <summary>
	/// <see cref="ArchiveDetailViewerPreviewControlView"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	public ArchiveDetailViewerPreviewControlView() {
		this.InitializeComponent();
		this.Unloaded += (_, _) => this.CancelLoading();
	}

	/// <inheritdoc/>
	protected override void OnViewModelChanged(IMediaItemViewModel? oldViewModel, IMediaItemViewModel? newViewModel) {
		base.OnViewModelChanged(oldViewModel, newViewModel);
		if (newViewModel == null) {
			this.PreviewImage.Source = null;
		}
		this.Bindings.Update();
		this.ResetPages(newViewModel?.FilePath);
	}

	/// <inheritdoc/>
	public bool MovePage(int delta) {
		if (this._filePath is not { } filePath || this._pages.Count <= 1) {
			return false;
		}
		var index = ArchivePageReader.MovePage(this._pageIndex, delta, this._pages.Count);
		if (index != this._pageIndex) {
			this._pageIndex = index;
			_ = this.ShowPageAsync(filePath, this.RestartLoading());
		}
		return true;
	}

	/// <summary>
	/// ホイール 1 ノッチで 1 ページめくります。下へ回すと次のページです。
	/// </summary>
	/// <param name="sender">イベント発生元。</param>
	/// <param name="e">イベント引数。</param>
	private void Root_PointerWheelChanged(object sender, PointerRoutedEventArgs e) {
		if (this._pages.Count <= 1) {
			return;
		}
		e.Handled = true;
		this._wheelDeltaAccumulator += e.GetCurrentPoint(this).Properties.MouseWheelDelta;
		const int notch = 120;
		while (Math.Abs(this._wheelDeltaAccumulator) >= notch) {
			var step = this._wheelDeltaAccumulator > 0 ? -1 : 1;
			this._wheelDeltaAccumulator += step * notch;
			this.MovePage(step);
		}
	}

	/// <summary>
	/// 表示するアーカイブが変わったら、ページ一覧を読み直して 1 ページ目を表示します。
	/// </summary>
	/// <param name="filePath">アーカイブのパス。null のときは何も表示しません。</param>
	private void ResetPages(string? filePath) {
		var token = this.RestartLoading();
		this._filePath = filePath;
		this._pages = [];
		this._pageIndex = 0;
		this._wheelDeltaAccumulator = 0;
		this.PageImage.Source = null;
		this.PreviewImage.Visibility = Visibility.Visible;
		this.PageIndicator.Visibility = Visibility.Collapsed;
		if (filePath != null && this._pageReader != null) {
			_ = this.LoadPagesAsync(filePath, token);
		}
	}

	/// <summary>
	/// ページ一覧を読み込み、1 ページ目を表示します。
	/// </summary>
	/// <param name="filePath">アーカイブのパス。</param>
	/// <param name="token">別のファイルに切り替わったときに取り消すトークン。</param>
	private async Task LoadPagesAsync(string filePath, CancellationToken token) {
		try {
			var pages = await this._pageReader!.GetPagesAsync(filePath, token);
			if (token.IsCancellationRequested) {
				return;
			}
			this._pages = pages;
			await this.ShowPageAsync(filePath, token);
		} catch (OperationCanceledException) {
			// 別のファイルに切り替わった
		} catch (Exception ex) {
			// 開けないアーカイブは代表サムネイルのまま表示する
			this._logger?.LogWarning(ex, "Failed to read archive pages: {FilePath}", filePath);
		}
	}

	/// <summary>
	/// 今のページを読み込んで表示します。
	/// </summary>
	/// <param name="filePath">アーカイブのパス。</param>
	/// <param name="token">別のページやファイルに切り替わったときに取り消すトークン。</param>
	private async Task ShowPageAsync(string filePath, CancellationToken token) {
		if (this._pageReader == null || this._pages.Count == 0) {
			return;
		}
		var index = this._pageIndex;
		this.UpdatePageIndicator();
		try {
			var bytes = await this._pageReader.ReadPageAsync(filePath, this._pages[index], token);
			if (token.IsCancellationRequested) {
				return;
			}
			using var stream = new InMemoryRandomAccessStream();
			using (var writer = new DataWriter(stream)) {
				writer.WriteBytes(bytes);
				await writer.StoreAsync();
				writer.DetachStream();
			}
			stream.Seek(0);
			var bitmap = new BitmapImage();
			await bitmap.SetSourceAsync(stream);
			if (token.IsCancellationRequested) {
				return;
			}
			this.PageImage.Source = bitmap;
			this.PreviewImage.Visibility = Visibility.Collapsed;
		} catch (OperationCanceledException) {
			// 別のページやファイルに切り替わった
		} catch (Exception ex) {
			this._logger?.LogWarning(ex, "Failed to show archive page {Index} of {FilePath}", index, filePath);
		}
	}

	/// <summary>
	/// 「今のページ / ページ数」の表示を更新します。1 ページしかないときは表示しません。
	/// </summary>
	private void UpdatePageIndicator() {
		if (this._pages.Count <= 1) {
			this.PageIndicator.Visibility = Visibility.Collapsed;
			return;
		}
		this.PageIndicatorText.Text = string.Create(CultureInfo.CurrentCulture, $"{this._pageIndex + 1} / {this._pages.Count}");
		this.PageIndicator.Visibility = Visibility.Visible;
	}

	/// <summary>
	/// 読み込み中の処理を取り消し、新しい取り消し用トークンを返します。
	/// </summary>
	/// <returns>新しいトークン。</returns>
	private CancellationToken RestartLoading() {
		this.CancelLoading();
		var cts = new CancellationTokenSource();
		this._loadCts = cts;
		return cts.Token;
	}

	/// <summary>
	/// 読み込み中の処理を取り消します。
	/// </summary>
	private void CancelLoading() {
		if (this._loadCts is { } cts) {
			this._loadCts = null;
			cts.Cancel();
			cts.Dispose();
		}
	}
}

/// <summary>
/// ArchiveDetailViewerPreviewControlView の基底クラス。
/// </summary>
public class ArchiveDetailViewerPreviewControlViewUserControl : UserControlBase<IMediaItemViewModel> {
}