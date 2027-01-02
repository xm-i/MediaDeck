using System.Collections.Generic;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media.Imaging;

namespace MediaDeck.Views.Panes.ViewerPanes;

/// <summary>
/// 地図ピン用サムネイルを適切な解像度でデコードし、UI スレッド専用の LRU キャッシュで再利用する添付プロパティ。
/// </summary>
public static class MapPinThumbnail {
	/// <summary>
	/// 地図ピンのデコード幅（物理ピクセル）。64px × 200% DPI を基準とする。
	/// </summary>
	private const int DecodePixelSize = 128;

	/// <summary>
	/// キャッシュするサムネイルの上限件数。
	/// </summary>
	private const int MaxCacheEntries = 256;

	private static readonly Dictionary<string, LinkedListNode<(string Uri, BitmapImage Bitmap)>> _cache = new(StringComparer.Ordinal);
	private static readonly LinkedList<(string Uri, BitmapImage Bitmap)> _lruList = new();

	/// <summary>
	/// 表示するサムネイルの URI の添付プロパティ。
	/// </summary>
	public static readonly DependencyProperty UriProperty =
		DependencyProperty.RegisterAttached(
			"Uri",
			typeof(string),
			typeof(MapPinThumbnail),
			new PropertyMetadata(null, OnUriChanged));

	/// <summary>
	/// サムネイルの URI を取得します。
	/// </summary>
	/// <param name="element">対象の <see cref="Image"/>。</param>
	/// <returns>サムネイルの URI。</returns>
	public static string? GetUri(DependencyObject element) {
		return (string?)element.GetValue(UriProperty);
	}

	/// <summary>
	/// サムネイルの URI を設定します。
	/// </summary>
	/// <param name="element">対象の <see cref="Image"/>。</param>
	/// <param name="value">サムネイルの URI。</param>
	public static void SetUri(DependencyObject element, string? value) {
		element.SetValue(UriProperty, value);
	}

	/// <summary>
	/// サムネイルの LRU キャッシュをすべて破棄します。サムネイル再生成時などに UI スレッドから呼び出します。
	/// </summary>
	public static void ClearCache() {
		_cache.Clear();
		_lruList.Clear();
	}

	/// <summary>
	/// URI 変更時にキャッシュまたは低負荷デコードした <see cref="BitmapImage"/> を <see cref="Image.Source"/> に設定します。
	/// </summary>
	/// <param name="d">対象の依存関係オブジェクト。</param>
	/// <param name="e">イベント引数。</param>
	private static void OnUriChanged(DependencyObject d, DependencyPropertyChangedEventArgs e) {
		if (d is not Image image) {
			return;
		}
		if (e.NewValue is not string uriString || !Uri.TryCreate(uriString, UriKind.Absolute, out var uri)) {
			image.Source = null;
			return;
		}

		if (_cache.TryGetValue(uriString, out var node)) {
			_lruList.Remove(node);
			_lruList.AddFirst(node);
			image.Source = node.Value.Bitmap;
			return;
		}

		var bitmap = new BitmapImage {
			DecodePixelType = DecodePixelType.Physical,
			DecodePixelWidth = DecodePixelSize,
			UriSource = uri,
		};

		var newNode = _lruList.AddFirst((uriString, bitmap));
		_cache[uriString] = newNode;

		while (_cache.Count > MaxCacheEntries && _lruList.Last is { } oldest) {
			_lruList.RemoveLast();
			_cache.Remove(oldest.Value.Uri);
		}

		image.Source = bitmap;
	}
}