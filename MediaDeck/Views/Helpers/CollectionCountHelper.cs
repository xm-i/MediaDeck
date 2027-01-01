using System.Collections;
using System.Collections.Specialized;
using System.Globalization;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace MediaDeck.Views.Helpers;

/// <summary>
/// コレクションの要素数を <see cref="TextBlock.Text"/> にリアクティブに表示するための添付プロパティヘルパー。
/// </summary>
public static class CollectionCountHelper {
	/// <summary>
	/// 要素数を監視する対象のコレクションを指定する添付プロパティ。
	/// </summary>
	public static readonly DependencyProperty SourceProperty =
		DependencyProperty.RegisterAttached(
			"Source",
			typeof(object),
			typeof(CollectionCountHelper),
			new PropertyMetadata(null, OnSourceChanged));

	/// <summary>
	/// <see cref="TextBlock"/> ごとの購読状態を保持する添付プロパティ。
	/// </summary>
	private static readonly DependencyProperty AttachmentProperty =
		DependencyProperty.RegisterAttached(
			"Attachment",
			typeof(Attachment),
			typeof(CollectionCountHelper),
			new PropertyMetadata(null));

	/// <summary>
	/// 要素数を監視する対象のコレクションを取得します。
	/// </summary>
	/// <param name="element">対象の <see cref="DependencyObject"/>。</param>
	/// <returns>監視対象のコレクション。</returns>
	public static object? GetSource(DependencyObject element) {
		return element.GetValue(SourceProperty);
	}

	/// <summary>
	/// 要素数を監視する対象のコレクションを設定します。
	/// </summary>
	/// <param name="element">対象の <see cref="DependencyObject"/>。</param>
	/// <param name="value">監視対象のコレクション。</param>
	public static void SetSource(DependencyObject element, object? value) {
		element.SetValue(SourceProperty, value);
	}

	private static void OnSourceChanged(DependencyObject d, DependencyPropertyChangedEventArgs e) {
		if (d is not TextBlock textBlock) {
			return;
		}

		if (e.NewValue is null) {
			if (textBlock.GetValue(AttachmentProperty) is Attachment oldAttachment) {
				oldAttachment.Dispose();
				textBlock.ClearValue(AttachmentProperty);
			}
			textBlock.Text = "0";
			return;
		}

		if (textBlock.GetValue(AttachmentProperty) is Attachment attachment) {
			attachment.UpdateSource(e.NewValue);
		} else {
			textBlock.SetValue(AttachmentProperty, new Attachment(textBlock, e.NewValue));
		}
	}

	/// <summary>
	/// <see cref="TextBlock"/> のライフサイクルに合わせて <see cref="INotifyCollectionChanged"/> の購読を管理します。
	/// </summary>
	private sealed class Attachment : IDisposable {
		private readonly TextBlock _textBlock;
		private object? _source;
		private INotifyCollectionChanged? _subscribedCollection;

		/// <summary>
		/// <see cref="Attachment"/> クラスの新しいインスタンスを初期化します。
		/// </summary>
		/// <param name="textBlock">件数を表示する <see cref="TextBlock"/>。</param>
		/// <param name="source">監視対象のコレクション。</param>
		public Attachment(TextBlock textBlock, object source) {
			this._textBlock = textBlock;
			this._textBlock.Loaded += this.OnLoaded;
			this._textBlock.Unloaded += this.OnUnloaded;
			this.UpdateSource(source);
		}

		/// <summary>
		/// 監視対象のコレクションを差し替えます。
		/// </summary>
		/// <param name="source">新しい監視対象のコレクション。</param>
		public void UpdateSource(object? source) {
			this.Unsubscribe();
			this._source = source;
			this.UpdateText();
			if (this._textBlock.IsLoaded) {
				this.Subscribe();
			}
		}

		/// <inheritdoc />
		public void Dispose() {
			this._textBlock.Loaded -= this.OnLoaded;
			this._textBlock.Unloaded -= this.OnUnloaded;
			this.Unsubscribe();
			this._source = null;
		}

		private void OnLoaded(object sender, RoutedEventArgs e) {
			this.Subscribe();
			this.UpdateText();
		}

		private void OnUnloaded(object sender, RoutedEventArgs e) {
			// Unloaded が遅れて届いた際に表示中であれば解除しない
			if (this._textBlock.IsLoaded) {
				return;
			}
			this.Unsubscribe();
		}

		private void Subscribe() {
			this.Unsubscribe();
			if (this._source is INotifyCollectionChanged notifyCollection) {
				notifyCollection.CollectionChanged += this.OnCollectionChanged;
				this._subscribedCollection = notifyCollection;
			}
		}

		private void Unsubscribe() {
			this._subscribedCollection?.CollectionChanged -= this.OnCollectionChanged;
			this._subscribedCollection = null;
		}

		private void OnCollectionChanged(object? sender, NotifyCollectionChangedEventArgs e) {
			this.UpdateText();
		}

		private void UpdateText() {
			var count = this._source is ICollection collection ? collection.Count : 0;
			this._textBlock.Text = count.ToString(CultureInfo.CurrentCulture);
		}
	}
}